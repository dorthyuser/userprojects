using System.Threading;

namespace SICustomerLookupOutFunction;

public interface ICustomerLookupService
{
    Task<ProcessingResult> ProcessAsync(string body, string? contentType, CancellationToken cancellationToken);
}