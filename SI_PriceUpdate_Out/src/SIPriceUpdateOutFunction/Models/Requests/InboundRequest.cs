namespace SIPriceUpdateOutFunction;

public sealed class InboundRequest
{
    public InboundRequest(string body, string? contentType, string? messageId, string? soapAction)
    {
        Body = body;
        ContentType = contentType;
        MessageId = messageId;
        SoapAction = soapAction;
    }

    public string Body { get; }

    public string? ContentType { get; }

    public string? MessageId { get; }

    public string? SoapAction { get; }
}