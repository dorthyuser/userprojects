using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace SIPriceUpdateOutFunction;

public sealed class PriceUpdateService(IStoresClient storesClient, ILogger<PriceUpdateService> logger) : IPriceUpdateService, IInOrderDelivery
{
    public async Task<InOrderOutcome> DeliverAsync(ServiceBusReceivedMessage message, CancellationToken cancellationToken)
    {
        try
        {
            var xml = message.Body.ToString();
            if (!XmlMessageHelper.IsWellFormedXml(xml))
            {
                logger.LogError("Queued message {MessageId} is not well-formed XML.", message.MessageId);
                return InOrderOutcome.Failed("Message is not well-formed XML.");
            }

            var mapped = XsltMapping.Transform("PriceToStore.xsl", xml, null);
            var originalId = MessageIdHelper.GetOriginalMessageId(message);
            var response = await storesClient.SubmitAsync(mapped, originalId, cancellationToken);

            if (response.StatusCode >= 200 && response.StatusCode <= 299)
            {
                return InOrderOutcome.Done;
            }

            logger.LogError("Stores receiver rejected message {MessageId} with status {StatusCode}.", originalId, response.StatusCode);
            return InOrderOutcome.Failed($"Receiver returned HTTP {response.StatusCode}.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to deliver queued price update message {MessageId}.", message.MessageId);
            return InOrderOutcome.Failed("Delivery failed.");
        }
    }
}
