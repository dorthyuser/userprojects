namespace SIPriceUpdateOutFunction;

public sealed record InboundResult(bool Accepted, bool IsSoap, string? Reason, string RequestBody)
{
    public static InboundResult Success() => new(true, false, null, string.Empty);

    public static InboundResult InvalidInboundMessage(bool isSoap, string reason, string requestBody) => new(false, isSoap, reason, requestBody);

    public static InboundResult InvalidMessageId(bool isSoap, string requestBody) => new(false, isSoap, "InvalidMessageId", requestBody);

    public static InboundResult QueueFailure(bool isSoap, string requestBody) => new(false, isSoap, "QueueFailure", requestBody);
}