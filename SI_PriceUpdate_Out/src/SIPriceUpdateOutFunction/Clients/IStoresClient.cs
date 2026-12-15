namespace SIPriceUpdateOutFunction;

public interface IStoresClient
{
    Task<ReceiverResponse> SubmitAsync(string body, string messageId, CancellationToken cancellationToken);
}