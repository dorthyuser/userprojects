namespace SIPriceUpdateOutFunction;

public interface IInboundService
{
    Task<InboundResult> HandleAsync(InboundRequest request, CancellationToken cancellationToken);
}
