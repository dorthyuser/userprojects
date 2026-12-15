using Azure.Messaging.ServiceBus;

namespace SIPriceUpdateOutFunction;

public interface IPriceUpdateService : IInOrderDelivery
{
    new Task<InOrderOutcome> DeliverAsync(ServiceBusReceivedMessage message, CancellationToken cancellationToken);
}