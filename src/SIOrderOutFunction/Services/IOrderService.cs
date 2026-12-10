using System.Threading;

namespace SIOrderOutFunction;

public interface IOrderService
{
    Task<ProcessedResponse> ProcessAsync(string body, string? contentType, CancellationToken cancellationToken);
}