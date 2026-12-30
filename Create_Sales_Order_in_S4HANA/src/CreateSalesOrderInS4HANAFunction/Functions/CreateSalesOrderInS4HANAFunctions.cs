using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace CreateSalesOrderInS4HANAFunction;

public sealed class CreateSalesOrderInS4HANAFunctions(ICreateSalesOrderInS4HANAService service)
{
    [Function("CreateSalesOrderInS4HANA")]
    public async Task<IActionResult> CreateSalesOrder(
        [HttpTrigger(AuthorizationLevel.Function, "get", "post", "put", "patch", "delete", Route = "http/corvane/salesorder/create")] HttpRequest req)
    {
        var ct = req.HttpContext.RequestAborted;
        var exchange = await CpiHttpSender.ToExchangeAsync(req, "", ct, "/corvane/salesorder/create");
        await service.ProcessAsync(exchange, ct);
        return CpiHttpSender.ToResult(exchange);
    }
}
