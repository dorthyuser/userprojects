using System.Threading;
using System.Threading.Tasks;

namespace SIPriceUpdateOutFunction;

public interface IStoresClient
{
    Task<ReceiverResponse> SubmitAsync(string mappedMessage, string messageId, CancellationToken cancellationToken);
}