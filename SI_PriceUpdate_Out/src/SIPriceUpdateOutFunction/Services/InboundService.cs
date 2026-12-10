using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;

namespace SIPriceUpdateOutFunction;

public sealed class InboundService(IMessageQueueClient messageQueueClient, ILogger<InboundService> logger) : IInboundService
{
    private static readonly Regex MessageIdPattern = new("^[A-Za-z0-9._:-]{1,100}$", RegexOptions.Compiled);

    public async Task<InboundResult> HandleAsync(string body, string? contentType, string messageIdHeader, string soapActionHeader, CancellationToken cancellationToken)
    {
        SoapEnvelopeHelper.SetLogger(logger);
        var isSoap = SoapEnvelopeHelper.IsSoapContentType(contentType) || SoapEnvelopeHelper.IsSoapEnvelope(body);

        string payload;
        try
        {
            payload = isSoap ? SoapEnvelopeHelper.ExtractBodyFirstChild(body) : XmlMessageHelper.ValidateXml(body);
        }
        catch (InvalidMessageException exception)
        {
            logger.LogWarning(exception, "Rejected unreadable inbound message.");
            return isSoap
                ? ErrorResults.SoapServerFault(SoapEnvelopeHelper.DetectSoapNamespace(body), "Failed to read XML message.")
                : ErrorResults.PlainTextServerError("Failed to read XML message.");
        }

        string messageId;
        if (string.IsNullOrWhiteSpace(messageIdHeader))
        {
            messageId = Guid.NewGuid().ToString("N");
            logger.LogWarning("Missing X-Message-ID header. Duplicate resend detection by sender message ID is not possible for generated ID {MessageId}.", messageId);
        }
        else if (!MessageIdPattern.IsMatch(messageIdHeader))
        {
            return isSoap
                ? ErrorResults.SoapClientFault(SoapEnvelopeHelper.DetectSoapNamespace(body), "Invalid X-Message-ID header.")
                : ErrorResults.PlainTextBadRequest("Invalid X-Message-ID header.");
        }
        else
        {
            messageId = messageIdHeader;
        }

        var serviceBusMessage = new ServiceBusMessage(BinaryData.FromString(payload))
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
            return InboundResult.Empty(200, null);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed to enqueue inbound message {MessageId}.", messageId);
            return isSoap
                ? ErrorResults.SoapServerFault(SoapEnvelopeHelper.DetectSoapNamespace(body), "Failed to queue message.")
                : ErrorResults.PlainTextServerError("Failed to queue message.");
        }
    }
}
