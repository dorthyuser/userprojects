namespace CustomerOrdersFromS4HANAFunction;

public interface ICustomerOrdersFromS4HANAService
{
    Task ProcessAsync(CpiExchange exchange, CancellationToken cancellationToken);
}
