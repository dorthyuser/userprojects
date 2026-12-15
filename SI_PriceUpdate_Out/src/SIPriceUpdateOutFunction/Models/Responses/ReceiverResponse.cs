namespace SIPriceUpdateOutFunction;

public sealed record ReceiverResponse(int StatusCode, string ContentType, string Body);