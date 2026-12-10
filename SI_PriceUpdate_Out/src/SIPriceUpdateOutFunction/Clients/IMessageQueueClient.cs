using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;

namespace SIPriceUpdateOutFunction;

public interface IMessageQueueClient
{
    Task EnqueueAsync(ServiceBusMessage message, CancellationToken cancellationToken);
}