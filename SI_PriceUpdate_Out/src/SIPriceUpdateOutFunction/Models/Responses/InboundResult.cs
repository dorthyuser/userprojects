namespace SIPriceUpdateOutFunction;

public sealed class InboundResult
{
    public InboundResult(int statusCode, string contentType, string body)
    {
        StatusCode = statusCode;
        ContentType = contentType;
        Body = body;
    }

    public int StatusCode { get; }

    public string ContentType { get; }

    public string Body { get; }
}
