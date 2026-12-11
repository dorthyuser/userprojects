namespace SIPriceUpdateOutFunction;

public sealed class InboundRequest(string body, string? contentType, string messageId, string soapAction)
{
    public string Body { get; } = body;

    public string? ContentType { get; } = contentType;

    public string MessageId { get; } = messageId;

    public string SoapAction { get; } = soapAction;
}