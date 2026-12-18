namespace SIPriceUpdateOutFunction;

public sealed class InboundResult
{
    private InboundResult(bool succeeded, InboundErrorKind error)
    {
        Succeeded = succeeded;
        Error = error;
    }

    public bool Succeeded { get; }

    public InboundErrorKind Error { get; }

    public static InboundResult Success() => new(true, InboundErrorKind.None);

    public static InboundResult InvalidXml() => new(false, InboundErrorKind.InvalidXml);

    public static InboundResult InvalidMessageId() => new(false, InboundErrorKind.InvalidMessageId);

    public static InboundResult QueueFailure() => new(false, InboundErrorKind.QueueFailure);
}
