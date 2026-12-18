namespace SIPriceUpdateOutFunction;

public sealed class ReceiverResponse
{
    public ReceiverResponse(int statusCode, string contentType, string body)
    {
        StatusCode = statusCode;
        ContentType = contentType;
        Body = body;
    }

    public int StatusCode { get; }

    public string ContentType { get; }

    public string Body { get; }
}
