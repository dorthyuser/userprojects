using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace SIPriceUpdateOutFunction;

public sealed class InboundService(IMessageQueueClient messageQueueClient, ILogger<InboundService> logger) : IInboundService
{
    private static readonly Regex MessageIdPattern = new(@"^[A-Za-z0-9._:-]{1,100}$", RegexOptions.Compiled);

    public async Task<InboundResult> HandleAsync(string body, string? contentType, string messageIdHeader, string soapActionHeader, CancellationToken cancellationToken)
    {
        var isSoap = SoapEnvelopeHelper.IsSoapContentType(contentType) || SoapEnvelopeHelper.IsSoapEnvelope(body);

        string payload;
        XNamespace? soapNamespace = null;

        try
        {
            payload = isSoap
                ? SoapEnvelopeHelper.ExtractBodyFirstChild(body, out soapNamespace)
                : XmlMessageHelper.NormalizeXml(body);
        }
        catch (InvalidMessageException ex)
        {
            logger.LogWarning(ex, "Invalid inbound message.");
            return isSoap && soapNamespace is not null
                ? InboundResult.From(500, "text/xml; charset=utf-8", SoapEnvelopeHelper.CreateFault(soapNamespace, "Client", ex.Message))
                : isSoap
                    ? InboundResult.From(500, "text/xml; charset=utf-8", SoapEnvelopeHelper.CreateFault(SoapEnvelopeHelper.Soap11Namespace, "Client", ex.Message))
                    : InboundResult.From(400, "text/plain; charset=utf-8", ex.Message);
        }
        catch (Exception ex) when (ex is not InvalidMessageException)
        {
            logger.LogError(ex, "Failed to read inbound message.");
            return isSoap
                ? InboundResult.From(500, "text/xml; charset=utf-8", SoapEnvelopeHelper.CreateFault(soapNamespace ?? SoapEnvelopeHelper.Soap11Namespace, "Server", "Failed to read message."))
                : InboundResult.From(500, "text/plain; charset=utf-8", "Failed to read message.");
        }

        var messageId = messageIdHeader;
        if (string.IsNullOrWhiteSpace(messageId))
        {
            messageId = Guid.NewGuid().ToString("N");
            logger.LogWarning("Missing X-Message-ID header. Generated message ID {MessageId}; duplicate resend detection is not possible for sender retries.", messageId);
        }
        else if (!MessageIdPattern.IsMatch(messageId))
        {
            const string invalidMessage = "Invalid X-Message-ID header.";
            return isSoap
                ? InboundResult.From(500, "text/xml; charset=utf-8", SoapEnvelopeHelper.CreateFault(soapNamespace ?? SoapEnvelopeHelper.Soap11Namespace, "Client", invalidMessage))
                : InboundResult.From(400, "text/plain; charset=utf-8", invalidMessage);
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
            return InboundResult.From(200, "text/plain; charset=utf-8", string.Empty);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to enqueue message {MessageId}.", messageId);
            return isSoap
                ? InboundResult.From(500, "text/xml; charset=utf-8", SoapEnvelopeHelper.CreateFault(soapNamespace ?? SoapEnvelopeHelper.Soap11Namespace, "Server", "Failed to queue message."))
                : InboundResult.From(500, "text/plain; charset=utf-8", "Failed to queue message.");
        }
    }
}