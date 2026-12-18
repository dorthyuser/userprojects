using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace SIPriceUpdateOutFunction;

public sealed class InboundService(IMessageQueueClient messageQueueClient, ILogger<InboundService> logger) : IInboundService
{
    public async Task<InboundResult> HandleAsync(InboundRequest request, CancellationToken cancellationToken)
    {
        if (!XmlMessageHelper.IsWellFormedXml(request.Body))
        {
            return InboundResult.InvalidXml();
        }

        var messageId = request.MessageId;
        if (string.IsNullOrWhiteSpace(messageId))
        {
            messageId = Guid.NewGuid().ToString("N");
            logger.LogWarning("Missing X-Message-ID header; generated message ID {MessageId}. A resend of this message cannot be detected as a duplicate.", messageId);
        }
        else if (!MessageIdValidator.IsValid(messageId))
        {
            return InboundResult.InvalidMessageId();
        }

        var serviceBusMessage = new ServiceBusMessage(BinaryData.FromString(request.Body))
        {
            MessageId = messageId,
            ContentType = "application/xml",
            SessionId = "PRICES"
        };

        if (!string.IsNullOrWhiteSpace(request.SoapAction))
        {
            serviceBusMessage.ApplicationProperties["soapAction"] = request.SoapAction;
        }

        try
        {
            await messageQueueClient.EnqueueAsync(serviceBusMessage, cancellationToken);
            return InboundResult.Success();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to enqueue price update message {MessageId}.", messageId);
            return InboundResult.QueueFailure();
        }
    }
}
