using System;
using System.Collections.Generic;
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
            var sourceXml = message.Body.ToString();
            var normalizedXml = XmlMessageHelper.NormalizeXml(sourceXml);
            var mappedXml = XsltMapping.Transform("PriceToStore.xsl", normalizedXml, new Dictionary<string, string>());
            var originalMessageId = MessageIdHelper.GetOriginalMessageId(message);

            var response = await storesClient.SubmitAsync(mappedXml, originalMessageId, cancellationToken);
            if (response.StatusCode >= 200 && response.StatusCode <= 299)
            {
                return InOrderOutcome.Done;
            }

            logger.LogError("Stores receiver returned non-success status {StatusCode} for message {MessageId}", response.StatusCode, originalMessageId);
            return InOrderOutcome.Failed($"Receiver returned HTTP {response.StatusCode}");
        }
        catch (InvalidMessageException ex)
        {
            logger.LogError(ex, "Queued message is invalid XML");
            return InOrderOutcome.Failed("Queued message is not valid XML");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to deliver queued price update message {MessageId}", message.MessageId);
            return InOrderOutcome.Failed("Receiver call or mapping failed");
        }
    }
}