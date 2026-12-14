namespace SIPriceUpdateOutFunction;

public sealed class InboundResult(int statusCode, string? body, string? contentType)
{
    public int StatusCode { get; } = statusCode;

    public string? Body { get; } = body;

    public string? ContentType { get; } = contentType;

    public static InboundResult Queued() => new(200, string.Empty, "text/plain");

    public static InboundResult InvalidPayload(bool isSoap, string requestBody) =>
        isSoap
            ? new(500, SoapEnvelopeHelper.CreateSoapFault(requestBody, "Server", "Invalid XML payload."), SoapEnvelopeHelper.GetSoapResponseContentType(requestBody))
            : new(500, "Invalid XML payload.", "text/plain");

    public static InboundResult InvalidMessageId(bool isSoap, string requestBody) =>
        isSoap
            ? new(500, SoapEnvelopeHelper.CreateSoapFault(requestBody, "Client", "Invalid X-Message-ID header."), SoapEnvelopeHelper.GetSoapResponseContentType(requestBody))
            : new(400, "Invalid X-Message-ID header.", "text/plain");

    public static InboundResult QueueFailure(bool isSoap, string requestBody) =>
        isSoap
            ? new(500, SoapEnvelopeHelper.CreateSoapFault(requestBody, "Server", "Message could not be queued."), SoapEnvelopeHelper.GetSoapResponseContentType(requestBody))
            : new(500, "Message could not be queued.", "text/plain");
}