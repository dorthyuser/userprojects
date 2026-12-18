using Azure.Messaging.ServiceBus;
using System.Threading;
using System.Threading.Tasks;

namespace SIPriceUpdateOutFunction;

public sealed class MessageQueueClient(ServiceBusClient serviceBusClient) : IMessageQueueClient
{
    private readonly ServiceBusSender _sender = serviceBusClient.CreateSender("pipo-si_priceupdate_out");

    public Task EnqueueAsync(ServiceBusMessage message, CancellationToken cancellationToken)
    {
        return _sender.SendMessageAsync(message, cancellationToken);
    }
}
