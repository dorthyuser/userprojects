using System.Threading;
using System.Threading.Tasks;

namespace CustomerLookupFromS4HANAFunction;

public interface ICustomerLookupFromS4HANAService
{
    Task ProcessAsync(CpiExchange exchange, CancellationToken cancellationToken);
}
