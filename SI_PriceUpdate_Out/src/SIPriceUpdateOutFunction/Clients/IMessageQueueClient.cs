using Azure.Messaging.ServiceBus;
using System.Threading;
using System.Threading.Tasks;

namespace SIPriceUpdateOutFunction;

public interface IMessageQueueClient
{
    Task EnqueueAsync(ServiceBusMessage message, CancellationToken cancellationToken);
}
