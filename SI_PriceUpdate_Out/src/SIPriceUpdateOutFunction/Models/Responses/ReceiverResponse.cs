namespace SIPriceUpdateOutFunction;

public sealed class ReceiverResponse
{
    public int StatusCode { get; set; }

    public string ContentType { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;
}
