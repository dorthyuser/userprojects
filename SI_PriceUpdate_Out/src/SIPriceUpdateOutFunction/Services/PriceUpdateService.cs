using System;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;

namespace SIPriceUpdateOutFunction;

public sealed class PriceUpdateService(IStoresClient storesClient, ILogger<PriceUpdateService> logger) : IPriceUpdateService, IInOrderDelivery
{
    public async Task<InOrderOutcome> DeliverAsync(ServiceBusReceivedMessage message, CancellationToken cancellationToken)
    {
        try
        {
            var xml = message.Body.ToString();
            var validated = XmlMessageHelper.ValidateAndNormalize(xml);
            var mapped = XsltMapping.Transform("PriceToStore.xsl", validated, null);

            var originalId = MessageIdHelper.GetOriginalMessageId(message);
            var response = await storesClient.SubmitAsync(mapped, originalId, cancellationToken);

            if (response.StatusCode >= 200 && response.StatusCode <= 299)
            {
                return InOrderOutcome.Done;
            }

            logger.LogError("Stores receiver returned non-success status {StatusCode} for message {MessageId}.", response.StatusCode, originalId);
            return InOrderOutcome.Failed($"Receiver returned HTTP {response.StatusCode}");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Failed to deliver queued price update message {MessageId}.", MessageIdHelper.GetOriginalMessageId(message));
            return InOrderOutcome.Failed("Delivery failed");
        }
    }
}