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
            var xml = XmlMessageHelper.ValidateXml(message.Body.ToString());
            var mapped = XsltMapping.Transform("PriceToStore.xsl", xml, new Dictionary<string, string>());
            var receiverMessageId = MessageIdHelper.GetOriginalMessageId(message);
            var response = await storesClient.SubmitAsync(mapped, receiverMessageId, cancellationToken);

            if (response.StatusCode >= 200 && response.StatusCode <= 299)
            {
                return InOrderOutcome.Done;
            }

            logger.LogError("Receiver returned non-success status {StatusCode} for message {MessageId}.", response.StatusCode, receiverMessageId);
            return InOrderOutcome.Failed($"Receiver returned HTTP {response.StatusCode}.");
        }
        catch (InvalidMessageException exception)
        {
            logger.LogError(exception, "Queued message is not valid XML.");
            return InOrderOutcome.Failed("Queued message is not valid XML.");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Failed to deliver queued price update.");
            return InOrderOutcome.Failed("Delivery to receiver failed.");
        }
    }
}