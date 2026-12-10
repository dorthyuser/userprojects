namespace SIPriceUpdateOutFunction;

/// <summary>
/// The in-order queue's state as its status and release calls answer it: running, stopped (at which message, why,
/// since when), draining (the stopped message is through, held messages are still to deliver) or busy (the queue is
/// working on a message: ask again in a minute). Waiting: the held messages, the stopped one included; Delivered: what
/// this release delivered. Added by the build: never write or change it.
/// </summary>
public sealed record InOrderQueueStatus(
    string Queue,
    string Session,
    string State,
    string? StoppedAtMessageId,
    string? Reason,
    DateTimeOffset? Since,
    int Waiting,
    int Delivered,
    string Message);
