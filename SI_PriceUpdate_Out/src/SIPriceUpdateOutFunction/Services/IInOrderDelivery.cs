using Azure.Messaging.ServiceBus;

namespace SIPriceUpdateOutFunction;

/// <summary>
/// The interface's processing of one message of the in-order queue, as the in-order queue (InOrderQueueProcessor) calls it: the
/// processing service implements it. It runs the mapping steps and sends the result to the receiver once, and answers
/// InOrderOutcome.Done or InOrderOutcome.Failed(…); it never settles the message (complete, abandon, defer,
/// dead-letter) — the in-order queue does. Added by the build: never write or change it.
/// </summary>
public interface IInOrderDelivery
{
    Task<InOrderOutcome> DeliverAsync(ServiceBusReceivedMessage message, CancellationToken cancellationToken);
}
