namespace SIPriceUpdateOutFunction;

public sealed class InboundRequest
{
    public InboundRequest(string body, string? contentType, string? messageId, string? soapAction)
    {
        Body = body;
        ContentType = contentType ?? string.Empty;
        MessageId = messageId ?? string.Empty;
        SoapAction = soapAction ?? string.Empty;
    }

    public string Body { get; }

    public string ContentType { get; }

    public string MessageId { get; }

    public string SoapAction { get; }
}
