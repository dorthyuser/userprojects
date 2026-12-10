using System.Threading;

namespace SICustomerLookupOutFunction;

public interface IErpClient
{
    Task<ReceiverResponse> LookupAsync(string messageBody, CancellationToken cancellationToken);
}