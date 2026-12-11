using System.Globalization;
using System.Text.Json.Serialization;
using Azure.Messaging.ServiceBus;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace SIPriceUpdateOutFunction;

/// <summary>
/// PI/PO's exactly-once-in-order queue (EOIO) on Azure Service Bus: the queue "pipo-si_priceupdate_out", whose session
/// "PRICES" is PI/PO's queue. One message at a time, in the order the messages came:
/// <list type="bullet">
/// <item>a message the receiver did not accept stays first: the queue waits (2, 4, 8 … at most 60 seconds) and tries it
/// again;</item>
/// <item>after StopAfterAttempts tries (the app setting InOrderQueue__StopAfterAttempts, 20 when not set: about a quarter
/// of an hour) the queue STOPS, as PI/PO's queue stops on an error: the message is set aside (deferred) and every later
/// message waits behind it, set aside in its turn, until an operator releases the queue (InOrderQueueFunctions) —
/// nothing is dead-lettered on its own and nothing overtakes;</item>
/// <item>the release delivers the held messages in their order while it holds the session, so no new message comes
/// between them.</item>
/// </list>
/// The session's state keeps which messages wait: their sequence numbers in order, and why the queue stopped. Every
/// change of it is written before the message is set aside, so a message set aside is never out of sight. Added by the
/// build: never write or change it.
/// </summary>
public sealed class InOrderQueueProcessor(ServiceBusClient client, IInOrderDelivery delivery, IConfiguration configuration, ILogger<InOrderQueueProcessor> logger)
{
    public const string QueueName = "pipo-si_priceupdate_out";
    public const string SessionId = "PRICES";

    public const string Running = "running";
    public const string Stopped = "stopped";
    public const string Draining = "draining";
    public const string Busy = "busy";

    private const string StopAfterSetting = "InOrderQueue:StopAfterAttempts";
    private const int DefaultStopAfter = 20;
    private const string ReleaseRoute = "inorder-queue/release";

    // An HTTP call to a function app ends after 230 seconds: a release delivers for at most this long, then answers
    private static readonly TimeSpan ReleaseTime = TimeSpan.FromSeconds(120);

    // The session's lock lasts the queue's lock duration (1 minute): renewed while the release delivers a message
    private static readonly TimeSpan LockRenewal = TimeSpan.FromSeconds(20);

    private int StopAfter =>
        int.TryParse(configuration[StopAfterSetting], NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n is >= 1 and <= 1000
            ? n
            : DefaultStopAfter;

    /// <summary>The Service Bus function's work for one message of the session.</summary>
    public async Task ProcessAsync(ServiceBusReceivedMessage message, ServiceBusMessageActions messageActions, ServiceBusSessionMessageActions sessionActions, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(messageActions);
        ArgumentNullException.ThrowIfNull(sessionActions);

        var state = Read(await sessionActions.GetSessionStateAsync(cancellationToken));
        if (state.Held.Count > 0)
        {
            await HoldAsync(message, state, messageActions, sessionActions, cancellationToken);
            return;
        }

        var stopAfter = StopAfter;
        if (message.DeliveryCount > stopAfter)
        {
            var failure = $"delivered {message.DeliveryCount} times without an outcome (the function stopped while it was processing it)";
            await StopAsync(message, failure, messageActions, sessionActions, cancellationToken);
            return;
        }

        var outcome = await DeliverAsync(message, cancellationToken);
        if (outcome.Delivered)
        {
            await messageActions.CompleteMessageAsync(message, cancellationToken);
            return;
        }

        var reason = outcome.Failure ?? "the receiver did not accept it";
        if (message.DeliveryCount >= stopAfter)
        {
            await StopAsync(message, reason, messageActions, sessionActions, cancellationToken);
            return;
        }

        var wait = TimeSpan.FromSeconds(Math.Min(60, Math.Pow(2, message.DeliveryCount)));
        logger.LogError(
            "Message {MessageId} of the in-order queue {Queue} failed (attempt {Attempt} of {StopAfter}): {Failure}. It is tried again in {Wait} s; later messages wait",
            message.MessageId, QueueName, message.DeliveryCount, stopAfter, reason.TrimEnd('.'), wait.TotalSeconds);
        await Task.Delay(wait, cancellationToken);
        await messageActions.AbandonMessageAsync(message, cancellationToken: cancellationToken);
    }

    /// <summary>The queue's state, for the operator.</summary>
    public async Task<InOrderQueueStatus> StatusAsync(CancellationToken cancellationToken)
    {
        var session = await AcceptAsync(cancellationToken);
        if (session is null)
        {
            return BusyStatus();
        }

        await using (session)
        {
            return StatusOf(Read(await session.GetSessionStateAsync(cancellationToken)), 0, null);
        }
    }

    /// <summary>
    /// The operator's release of a stopped queue: the stopped message is tried again (or, cancelStopped, set aside for
    /// good in the dead-letter queue), then the held messages are delivered in their order. A message that fails again
    /// stops the queue at it. What is left after ReleaseTime waits for the next release.
    /// </summary>
    public async Task<InOrderQueueStatus> ReleaseAsync(bool cancelStopped, CancellationToken cancellationToken)
    {
        var session = await AcceptAsync(cancellationToken);
        if (session is null)
        {
            return BusyStatus();
        }

        await using (session)
        {
            var state = Read(await session.GetSessionStateAsync(cancellationToken));
            if (state.Held.Count == 0)
            {
                return StatusOf(state, 0, "The queue is not stopped: nothing to release");
            }

            var until = DateTimeOffset.UtcNow + ReleaseTime;
            var delivered = 0;
            while (state.Held.Count > 0 && DateTimeOffset.UtcNow < until)
            {
                await session.RenewSessionLockAsync(cancellationToken);
                var held = await ReceiveHeldAsync(session, state.Held[0], cancellationToken);
                if (held is null)
                {
                    // Settled already (or expired): nothing to deliver
                    state.Advance();
                    await SaveAsync(session, state, cancellationToken);
                    continue;
                }

                if (cancelStopped && state.StoppedAt is not null)
                {
                    await session.DeadLetterMessageAsync(held, "CancelledByOperator", $"Cancelled by the release of the in-order queue; it had stopped on: {state.Reason}", cancellationToken);
                    logger.LogWarning("Message {MessageId} of the in-order queue {Queue} is cancelled by the release: it is in the dead-letter queue", held.MessageId, QueueName);
                    state.Advance();
                    await SaveAsync(session, state, cancellationToken);
                    continue;
                }

                var outcome = await DeliverHeldAsync(session, held, cancellationToken);
                if (!outcome.Delivered)
                {
                    // It stays set aside, first: the queue stops at it again
                    await session.AbandonMessageAsync(held, cancellationToken: cancellationToken);
                    state.StoppedAt = held.MessageId;
                    state.Reason = outcome.Failure ?? "the receiver did not accept it";
                    state.Since = DateTimeOffset.UtcNow;
                    await SaveAsync(session, state, cancellationToken);
                    logger.LogCritical(
                        "The release of the in-order queue {Queue} stopped at message {MessageId}: {Failure}. {Waiting} message(s) wait",
                        QueueName, held.MessageId, state.Reason.TrimEnd('.'), state.Held.Count);
                    return StatusOf(state, delivered, $"Still stopped: message {held.MessageId} failed again ({state.Reason.TrimEnd('.')}); {delivered} message(s) delivered before it");
                }

                await session.CompleteMessageAsync(held, cancellationToken);
                delivered++;
                state.Advance();
                await SaveAsync(session, state, cancellationToken);
            }

            logger.LogWarning(
                "The release of the in-order queue {Queue} delivered {Delivered} message(s); {Waiting} still waiting",
                QueueName, delivered, state.Held.Count);
            return StatusOf(state, delivered, state.Held.Count == 0
                ? $"Released: {delivered} message(s) delivered in order; the queue runs again"
                : $"{delivered} message(s) delivered; {state.Held.Count} still waiting: release again to deliver them");
        }
    }

    // The queue is stopped, or the release has not delivered every held message yet: this message waits behind them
    private async Task HoldAsync(ServiceBusReceivedMessage message, HeldMessages state, ServiceBusMessageActions messageActions, ServiceBusSessionMessageActions sessionActions, CancellationToken cancellationToken)
    {
        if (!state.Held.Contains(message.SequenceNumber))
        {
            state.Held.Add(message.SequenceNumber);
            await sessionActions.SetSessionStateAsync(Write(state), cancellationToken);
        }

        await messageActions.DeferMessageAsync(message, cancellationToken: cancellationToken);
        // The release can take the session between two messages
        await sessionActions.ReleaseSession(cancellationToken);
        logger.LogWarning(
            "Message {MessageId} waits: the in-order queue {Queue} is {State} ({Waiting} message(s) waiting). Release it: POST /{Route}",
            message.MessageId, QueueName, state.StoppedAt is null ? Draining : Stopped, state.Held.Count, ReleaseRoute);
    }

    private async Task StopAsync(ServiceBusReceivedMessage message, string failure, ServiceBusMessageActions messageActions, ServiceBusSessionMessageActions sessionActions, CancellationToken cancellationToken)
    {
        var state = new HeldMessages { Held = [message.SequenceNumber], StoppedAt = message.MessageId, Reason = failure, Since = DateTimeOffset.UtcNow };
        await sessionActions.SetSessionStateAsync(Write(state), cancellationToken);
        await messageActions.DeferMessageAsync(message, cancellationToken: cancellationToken);
        await sessionActions.ReleaseSession(cancellationToken);
        logger.LogCritical(
            "The in-order queue {Queue} (PI/PO queue {Session}) is STOPPED at message {MessageId} after {Attempts} attempt(s): {Failure}. Later messages wait. Fix the cause, then release it with the function app's master key: POST /{Route}?action=resend (or action=cancel to set this message aside for good)",
            QueueName, SessionId, message.MessageId, message.DeliveryCount, failure.TrimEnd('.'), ReleaseRoute);
    }

    // The interface's delivery; an exception (a receiver's time-out too) is a failure like any other
    private async Task<InOrderOutcome> DeliverAsync(ServiceBusReceivedMessage message, CancellationToken cancellationToken)
    {
        try
        {
            return await delivery.DeliverAsync(message, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Message {MessageId} of the in-order queue {Queue} could not be delivered", message.MessageId, QueueName);
            return InOrderOutcome.Failed($"{ex.GetType().Name} while delivering it");
        }
    }

    private async Task<InOrderOutcome> DeliverHeldAsync(ServiceBusSessionReceiver session, ServiceBusReceivedMessage message, CancellationToken cancellationToken)
    {
        using var delivering = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var keeping = KeepSessionAsync(session, delivering.Token);
        try
        {
            return await DeliverAsync(message, cancellationToken);
        }
        finally
        {
            await delivering.CancelAsync();
            await keeping;
        }
    }

    private async Task KeepSessionAsync(ServiceBusSessionReceiver session, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(LockRenewal, cancellationToken);
                await session.RenewSessionLockAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // The delivery ended
        }
        catch (ServiceBusException ex)
        {
            logger.LogWarning(ex, "The release of the in-order queue {Queue} could not renew the session's lock", QueueName);
        }
    }

    // A held message by its sequence number: set aside (deferred) as a rule. Still in the queue when the function stopped
    // between noting it and setting it aside: then it is the session's first waiting message
    private static async Task<ServiceBusReceivedMessage?> ReceiveHeldAsync(ServiceBusSessionReceiver session, long sequenceNumber, CancellationToken cancellationToken)
    {
        try
        {
            var deferred = await session.ReceiveDeferredMessagesAsync([sequenceNumber], cancellationToken);
            if (deferred.Count > 0)
            {
                return deferred[0];
            }
        }
        catch (ServiceBusException ex) when (ex.Reason == ServiceBusFailureReason.MessageNotFound)
        {
            // Not set aside: looked for below
        }

        var peeked = await session.PeekMessageAsync(sequenceNumber, cancellationToken);
        if (peeked is null || peeked.SequenceNumber != sequenceNumber || peeked.State != ServiceBusMessageState.Active)
        {
            return null;
        }

        var next = await session.ReceiveMessageAsync(TimeSpan.FromSeconds(5), cancellationToken);
        if (next is null || next.SequenceNumber == sequenceNumber)
        {
            return next;
        }

        await session.AbandonMessageAsync(next, cancellationToken: cancellationToken);
        return null;
    }

    private async Task<ServiceBusSessionReceiver?> AcceptAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await client.AcceptSessionAsync(QueueName, SessionId, cancellationToken: cancellationToken);
        }
        catch (ServiceBusException ex) when (ex.Reason is ServiceBusFailureReason.SessionCannotBeLocked or ServiceBusFailureReason.ServiceTimeout)
        {
            logger.LogInformation("The in-order queue {Queue} is busy with a message ({Reason}): ask again in a minute", QueueName, ex.Reason);
            return null;
        }
    }

    private static Task SaveAsync(ServiceBusSessionReceiver session, HeldMessages state, CancellationToken cancellationToken) =>
        session.SetSessionStateAsync(Write(state), cancellationToken);

    private static HeldMessages Read(BinaryData? state) =>
        state is null || state.ToMemory().IsEmpty ? new HeldMessages() : state.ToObjectFromJson<HeldMessages>() ?? new HeldMessages();

    private static BinaryData Write(HeldMessages state) =>
        state.Held.Count == 0 ? BinaryData.Empty : BinaryData.FromObjectAsJson(state);

    private static InOrderQueueStatus StatusOf(HeldMessages state, int delivered, string? note)
    {
        var name = state.Held.Count == 0 ? Running : state.StoppedAt is null ? Draining : Stopped;
        var message = note ?? name switch
        {
            Running => "The queue runs",
            Stopped => $"Stopped at message {state.StoppedAt}: {state.Reason?.TrimEnd('.')}. Release it: POST /{ReleaseRoute}?action=resend (or action=cancel)",
            _ => $"{state.Held.Count} held message(s) still to deliver: POST /{ReleaseRoute}"
        };
        return new InOrderQueueStatus(QueueName, SessionId, name, state.StoppedAt, state.Reason, state.Since, state.Held.Count, delivered, message);
    }

    private static InOrderQueueStatus BusyStatus() =>
        new(QueueName, SessionId, Busy, null, null, null, 0, 0, "The queue is working on a message right now: ask again in a minute");

    // The session's state: the held messages' sequence numbers in their order (the stopped one first), and why it stopped
    private sealed class HeldMessages
    {
        [JsonPropertyName("held")]
        public List<long> Held { get; init; } = [];

        [JsonPropertyName("stoppedAt")]
        public string? StoppedAt { get; set; }

        [JsonPropertyName("reason")]
        public string? Reason { get; set; }

        [JsonPropertyName("since")]
        public DateTimeOffset? Since { get; set; }

        // The first held message is through: the queue is no longer stopped at it
        public void Advance()
        {
            Held.RemoveAt(0);
            StoppedAt = null;
            Reason = null;
            Since = null;
        }
    }
}
