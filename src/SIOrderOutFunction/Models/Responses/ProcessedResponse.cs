namespace SIOrderOutFunction;

public class ProcessedResponse
{
    public ProcessedResponse(int statusCode, string contentType, string body)
    {
        StatusCode = statusCode;
        ContentType = contentType;
        Body = body;
    }

    public int StatusCode { get; }

    public string ContentType { get; }

    public string Body { get; }
}