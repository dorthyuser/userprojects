using System.Threading;

namespace SIOrderOutFunction;

public interface IErpClient
{
    Task<ReceiverResponse> SubmitAsync(string body, CancellationToken cancellationToken);
}