using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace CustomerOrdersFromS4HANAFunction;

public sealed class CustomerOrdersFromS4HANAFunctions(ICustomerOrdersFromS4HANAService service)
{
    [Function("CustomerOrdersFromS4HANA")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "get", "post", "put", "patch", "delete", Route = "http/corvane/customer/orders")] HttpRequest req)
    {
        var ct = req.HttpContext.RequestAborted;
        var exchange = await CpiHttpSender.ToExchangeAsync(req, "", ct, "/corvane/customer/orders");
        await service.ProcessAsync(exchange, ct);
        return CpiHttpSender.ToResult(exchange);
    }
}
