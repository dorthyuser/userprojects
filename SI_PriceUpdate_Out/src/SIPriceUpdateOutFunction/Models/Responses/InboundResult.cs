namespace SIPriceUpdateOutFunction;

public sealed class InboundResult
{
    public int StatusCode { get; init; }

    public string ContentType { get; init; } = string.Empty;

    public string Body { get; init; } = string.Empty;

    public static InboundResult From(int statusCode, string contentType, string body)
    {
        return new InboundResult
        {
            StatusCode = statusCode,
            ContentType = contentType,
            Body = body
        };
    }
}