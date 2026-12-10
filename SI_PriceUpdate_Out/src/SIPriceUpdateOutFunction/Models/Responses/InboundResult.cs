namespace SIPriceUpdateOutFunction;

public sealed class InboundResult
{
    public int StatusCode { get; init; }

    public string? ContentType { get; init; }

    public string Body { get; init; } = string.Empty;

    public static InboundResult Empty(int statusCode, string? contentType)
    {
        return new InboundResult
        {
            StatusCode = statusCode,
            ContentType = contentType,
            Body = string.Empty
        };
    }

    public static InboundResult WithBody(int statusCode, string contentType, string body)
    {
        return new InboundResult
        {
            StatusCode = statusCode,
            ContentType = contentType,
            Body = body
        };
    }
}