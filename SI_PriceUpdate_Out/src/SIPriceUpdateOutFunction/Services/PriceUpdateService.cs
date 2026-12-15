using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;

namespace SIPriceUpdateOutFunction;

public sealed class PriceUpdateService(IStoresClient storesClient, ILogger<PriceUpdateService> logger) : IPriceUpdateService, IInOrderDelivery
{
    public async Task<InOrderOutcome> DeliverAsync(ServiceBusReceivedMessage message, CancellationToken cancellationToken)
    {
        try
        {
            var sourceXml = XmlMessageHelper.NormalizeXml(message.Body.ToString());
            var mappedXml = XsltMapping.Transform("PriceToStore.xsl", sourceXml, null);

            var originalId = MessageHeaderHelper.GetOriginalMessageId(message);
            var response = await storesClient.SubmitAsync(mappedXml, originalId, cancellationToken);

            if (response.StatusCode >= 200 && response.StatusCode <= 299)
            {
                return InOrderOutcome.Done;
            }

            logger.LogError("Stores receiver returned non-success status {StatusCode} for message {MessageId}.", response.StatusCode, originalId);
            return InOrderOutcome.Failed($"Receiver returned HTTP {response.StatusCode}.");
        }
        catch (Exception ex) when (ex is InvalidMessageException)
        {
            logger.LogError(ex, "Invalid queued XML message.");
            return InOrderOutcome.Failed("Queued message is not valid XML.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to deliver queued price update.");
            return InOrderOutcome.Failed("Delivery to receiver failed.");
        }
    }
}