using Azure.Messaging.ServiceBus;

namespace SIPriceUpdateOutFunction;

public interface IMessageQueueClient
{
    Task EnqueueAsync(ServiceBusMessage message, CancellationToken cancellationToken);
}
