namespace CreateSalesOrderInS4HANAFunction;

public interface ICreateSalesOrderInS4HANAService
{
    Task ProcessAsync(CpiExchange exchange, CancellationToken cancellationToken);
}
