using System.Threading;
using System.Threading.Tasks;

namespace SIPriceUpdateOutFunction;

public interface IInboundService
{
    Task<InboundResult> HandleAsync(InboundRequest request, CancellationToken cancellationToken);
}
