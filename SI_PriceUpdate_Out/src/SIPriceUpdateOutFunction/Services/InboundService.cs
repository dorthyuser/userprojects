using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;

namespace SIPriceUpdateOutFunction;

public sealed class InboundService(
    IMessageQueueClient messageQueueClient,
    ILogger<InboundService> logger) : IInboundService
{
    public async Task<InboundResult> HandleAsync(InboundRequest request, CancellationToken cancellationToken)
    {
        if (!XmlMessageHelper.IsWellFormedXml(request.Body))
        {
            return new InboundResult(400, "text/plain", "Request body must be well-formed XML.");
        }

        var messageId = request.MessageId;
        if (string.IsNullOrWhiteSpace(messageId))
        {
            messageId = Guid.NewGuid().ToString("N");
            logger.LogWarning("Request header X-Message-ID is missing; generated message ID {MessageId}. Duplicate resend detection is not possible for this sender call.", messageId);
        }
        else if (!MessageIdValidator.IsValid(messageId))
        {
            return new InboundResult(400, "text/plain", "Header X-Message-ID is invalid.");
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
            return new InboundResult(200, "text/plain", string.Empty);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to enqueue price update message {MessageId}.", messageId);
            return new InboundResult(500, "text/plain", "Unexpected error.");
        }
    }
}
