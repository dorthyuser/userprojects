using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;

namespace SIPriceUpdateOutFunction;

public sealed class MessageQueueClient(ServiceBusSender sender) : IMessageQueueClient
{
    public Task EnqueueAsync(ServiceBusMessage message, CancellationToken cancellationToken)
    {
        return sender.SendMessageAsync(message, cancellationToken);
    }
}