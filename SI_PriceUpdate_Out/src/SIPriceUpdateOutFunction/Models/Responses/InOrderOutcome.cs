namespace SIPriceUpdateOutFunction;

/// <summary>
/// What delivering one message of the in-order queue gave: delivered (the receiver accepted it, or a routed message's
/// copies are queued) or failed, with what failed in words — never a secret, never the message. The interface's
/// processing service answers it (IInOrderDelivery); the in-order queue (InOrderQueueProcessor) settles the message by it.
/// Added by the build: never write or change it.
/// </summary>
public sealed record InOrderOutcome(bool Delivered, string? Failure)
{
    /// <summary>The receiver accepted the message (or a routed message's copies are queued).</summary>
    public static InOrderOutcome Done { get; } = new(true, null);

    /// <summary>The message failed: the in-order queue keeps it first and tries it again.</summary>
    public static InOrderOutcome Failed(string failure) => new(false, failure);
}
