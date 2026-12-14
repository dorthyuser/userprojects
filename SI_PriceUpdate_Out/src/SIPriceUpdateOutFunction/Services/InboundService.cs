using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Logging;

namespace SIPriceUpdateOutFunction;

public sealed class InboundService(IMessageQueueClient messageQueueClient, ILogger<InboundService> logger) : IInboundService
{
    private static readonly Regex MessageIdPattern = new("^[A-Za-z0-9._:-]{1,100}$", RegexOptions.Compiled);

    public async Task<InboundResult> HandleAsync(InboundRequest request, CancellationToken cancellationToken)
    {
        var isSoap = SoapEnvelopeHelper.IsSoapContent(request.ContentType, request.Body);
        string messageBody;

        try
        {
            messageBody = isSoap
                ? SoapEnvelopeHelper.ExtractSoapBodyFirstChild(request.Body)
                : XmlMessageHelper.ValidateAndNormalize(request.Body);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to read inbound XML message.");
            return InboundResult.InvalidPayload(isSoap, request.Body);
        }

        var messageId = request.MessageId;
        if (string.IsNullOrWhiteSpace(messageId))
        {
            messageId = Guid.NewGuid().ToString("N");
            logger.LogWarning("Missing X-Message-ID header. Generated message ID {MessageId}; duplicate resend detection is not possible for the sender.", messageId);
        }
        else if (!MessageIdPattern.IsMatch(messageId))
        {
            return InboundResult.InvalidMessageId(isSoap, request.Body);
        }

        var queueMessage = new ServiceBusMessage(BinaryData.FromString(messageBody))
        {
            MessageId = messageId,
            ContentType = "application/xml",
            SessionId = "PRICES"
        };

        if (!string.IsNullOrWhiteSpace(request.SoapAction))
        {
            queueMessage.ApplicationProperties["soapAction"] = request.SoapAction;
        }

        try
        {
            await messageQueueClient.EnqueueAsync(queueMessage, cancellationToken);
            return InboundResult.Queued();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to enqueue inbound message {MessageId}.", messageId);
            return InboundResult.QueueFailure(isSoap, request.Body);
        }
    }
}