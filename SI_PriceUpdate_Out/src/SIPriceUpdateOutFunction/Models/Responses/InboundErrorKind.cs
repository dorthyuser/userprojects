namespace SIPriceUpdateOutFunction;

public enum InboundErrorKind
{
    None = 0,
    InvalidXml = 1,
    InvalidMessageId = 2,
    QueueFailure = 3
}
