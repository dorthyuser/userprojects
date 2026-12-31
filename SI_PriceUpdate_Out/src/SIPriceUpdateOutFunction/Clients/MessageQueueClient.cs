using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;

namespace SIPriceUpdateOutFunction;

public sealed class MessageQueueClient(ServiceBusClient serviceBusClient, ILogger<MessageQueueClient> logger) : IMessageQueueClient
{
    private readonly ServiceBusSender _sender = serviceBusClient.CreateSender("pipo-si_priceupdate_out");

    public async Task EnqueueAsync(ServiceBusMessage message, CancellationToken cancellationToken)
    {
        logger.LogInformation("Enqueuing message {MessageId} to queue pipo-si_priceupdate_out.", message.MessageId);
        await _sender.SendMessageAsync(message, cancellationToken);
    }
}
