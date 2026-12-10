using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;

namespace SIPriceUpdateOutFunction;

public sealed class InboundService(IMessageQueueClient messageQueueClient, ILogger<InboundService> logger) : IInboundService
{
    private static readonly Regex MessageIdPattern = new(@"^[A-Za-z0-9._:-]{1,100}$", RegexOptions.Compiled);

    public async Task<InboundResult> HandleAsync(string body, string? contentType, string messageIdHeader, string soapActionHeader, CancellationToken cancellationToken)
    {
        var isSoap = SoapEnvelopeHelper.IsSoapContentType(contentType) || SoapEnvelopeHelper.LooksLikeSoapEnvelope(body);
        string payload;

        try
        {
            payload = isSoap ? SoapEnvelopeHelper.ExtractBodyFirstChild(body) : XmlMessageHelper.NormalizeXml(body);
        }
        catch (InvalidMessageException ex)
        {
            logger.LogWarning(ex, "Rejected inbound price update because the XML payload could not be read");
            return InboundResult.InvalidInboundMessage(isSoap, ex.Message, body);
        }

        string messageId;
        if (string.IsNullOrWhiteSpace(messageIdHeader))
        {
            messageId = Guid.NewGuid().ToString("N");
            logger.LogWarning("Missing X-Message-ID header; duplicate resend detection is not possible for generated message id {MessageId}", messageId);
        }
        else if (!MessageIdPattern.IsMatch(messageIdHeader))
        {
            logger.LogWarning("Rejected inbound price update because X-Message-ID header format is invalid");
            return InboundResult.InvalidMessageId(isSoap, body);
        }
        else
        {
            messageId = messageIdHeader;
        }

        var queueMessage = new ServiceBusMessage(BinaryData.FromString(payload))
        {
            MessageId = messageId,
            ContentType = "application/xml",
            SessionId = "PRICES"
        };

        if (!string.IsNullOrWhiteSpace(soapActionHeader))
        {
            queueMessage.ApplicationProperties["soapAction"] = soapActionHeader;
        }

        try
        {
            await messageQueueClient.EnqueueAsync(queueMessage, cancellationToken);
            return InboundResult.Success();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to enqueue inbound price update message {MessageId}", messageId);
            return InboundResult.QueueFailure(isSoap, body);
        }
    }
}