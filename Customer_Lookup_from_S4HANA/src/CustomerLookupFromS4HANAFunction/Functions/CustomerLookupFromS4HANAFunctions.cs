using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using System.Threading.Tasks;

namespace CustomerLookupFromS4HANAFunction;

public sealed class CustomerLookupFromS4HANAFunctions(ICustomerLookupFromS4HANAService service)
{
    [Function("CustomerLookupFromS4HANA")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "get", "post", "put", "patch", "delete", Route = "http/corvane/customer/lookup")] HttpRequest req)
    {
        var exchange = await CpiHttpSender.ToExchangeAsync(req, "", req.HttpContext.RequestAborted, "/corvane/customer/lookup");
        await service.ProcessAsync(exchange, req.HttpContext.RequestAborted);
        return CpiHttpSender.ToResult(exchange);
    }
}
