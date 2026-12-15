using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;

namespace SIPriceUpdateOutFunction;

public sealed class PriceUpdateService(
    IStoresClient storesClient,
    ILogger<PriceUpdateService> logger) : IPriceUpdateService, IInOrderDelivery
{
    public async Task<InOrderOutcome> DeliverAsync(ServiceBusReceivedMessage message, CancellationToken cancellationToken)
    {
        try
        {
            var sourceXml = message.Body.ToString();
            if (!XmlMessageHelper.IsWellFormedXml(sourceXml))
            {
                logger.LogError("Queued message {MessageId} is not well-formed XML.", message.MessageId);
                return InOrderOutcome.Failed("Queued message is not well-formed XML.");
            }

            var mappedXml = XsltMapping.Transform("PriceToStore.xsl", sourceXml, null);
            var receiverMessageId = MessageIdHelper.GetOriginalMessageId(message);
            var response = await storesClient.SubmitAsync(mappedXml, receiverMessageId, cancellationToken);

            if (response.StatusCode >= 200 && response.StatusCode <= 299)
            {
                return InOrderOutcome.Done;
            }

            logger.LogError("Stores receiver returned status {StatusCode} for message {MessageId}.", response.StatusCode, receiverMessageId);
            return InOrderOutcome.Failed($"Receiver returned HTTP {response.StatusCode}.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Failed to deliver queued price update message {MessageId}.", message.MessageId);
            return InOrderOutcome.Failed("Delivery to receiver failed.");
        }
    }
}