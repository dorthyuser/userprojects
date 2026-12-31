using System.Xml.Linq;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;

namespace SIPriceUpdateOutFunction;

public sealed class PriceUpdateService(IStoresClient storesClient, ILogger<PriceUpdateService> logger) : IPriceUpdateService, IInOrderDelivery
{
    public async Task<InOrderOutcome> DeliverAsync(ServiceBusReceivedMessage message, CancellationToken cancellationToken)
    {
        try
        {
            var sourceXml = message.Body.ToString();
            _ = XDocument.Parse(sourceXml);

            var mappedXml = XsltMapping.Transform("PriceToStore.xsl", sourceXml, null);
            _ = XDocument.Parse(mappedXml);

            var originalMessageId = MessageIdHelper.GetOriginalMessageId(message);
            var receiverResponse = await storesClient.SubmitAsync(mappedXml, originalMessageId, cancellationToken);

            if (receiverResponse.StatusCode >= 200 && receiverResponse.StatusCode <= 299)
            {
                return InOrderOutcome.Done;
            }

            logger.LogError("Receiver returned non-success status {StatusCode} for message {MessageId}.", receiverResponse.StatusCode, originalMessageId);
            return InOrderOutcome.Failed($"Receiver returned HTTP {receiverResponse.StatusCode}");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Failed to process queued price update message {MessageId}.", message.MessageId);
            return InOrderOutcome.Failed("Processing failed");
        }
    }
}
