using System.Text.RegularExpressions;
using System.Xml.Linq;
using Azure.Messaging.ServiceBus;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace SIPriceUpdateOutFunction;

public sealed class InboundService(IMessageQueueClient messageQueueClient, ILogger<InboundService> logger) : IInboundService
{
    private static readonly Regex MessageIdPattern = new("^[A-Za-z0-9._:-]{1,100}$", RegexOptions.Compiled);

    public async Task<IActionResult> HandleAsync(string body, string messageIdHeader, string soapActionHeader, CancellationToken cancellationToken)
    {
        if (!IsWellFormedXml(body))
        {
            return ErrorResults.InvalidXml();
        }

        var messageId = messageIdHeader;
        if (string.IsNullOrWhiteSpace(messageId))
        {
            messageId = Guid.NewGuid().ToString("N");
            logger.LogWarning("Request arrived without X-Message-ID. Generated message id {MessageId}; duplicate resend detection is not possible for sender retries.", messageId);
        }
        else if (!MessageIdPattern.IsMatch(messageId))
        {
            return ErrorResults.InvalidMessageId();
        }

        var serviceBusMessage = new ServiceBusMessage(BinaryData.FromString(body))
        {
            MessageId = messageId,
            ContentType = "application/xml",
            SessionId = "PRICES"
        };

        if (!string.IsNullOrWhiteSpace(soapActionHeader))
        {
            serviceBusMessage.ApplicationProperties["soapAction"] = soapActionHeader;
        }

        try
        {
            await messageQueueClient.EnqueueAsync(serviceBusMessage, cancellationToken);
            return new ContentResult
            {
                StatusCode = 200,
                Content = string.Empty,
                ContentType = "text/plain"
            };
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed to enqueue message {MessageId}.", messageId);
            return ErrorResults.QueueFailed();
        }
    }

    private static bool IsWellFormedXml(string body)
    {
        try
        {
            _ = XDocument.Parse(body);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
