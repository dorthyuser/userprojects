using System.Threading;
using System.Threading.Tasks;

namespace SIPriceUpdateOutFunction;

public interface IInboundService
{
    Task<InboundResult> HandleAsync(string body, string? contentType, string messageIdHeader, string soapActionHeader, CancellationToken cancellationToken);
}