using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using System.IO;
using System.Threading.Tasks;

namespace SIPriceUpdateOutFunction;

public sealed class PriceUpdateFunctions(IInboundService inboundService, ILogger<PriceUpdateFunctions> logger)
{
    [Function("ReceivePriceUpdate")]
    public async Task<IActionResult> ReceiveAsync(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "BS_ERP/SI_PriceUpdate_Out")] HttpRequest req)
    {
        logger.LogInformation("Handling operation {Operation}", "ReceivePriceUpdate");

        using var reader = new StreamReader(req.Body);
        var body = await reader.ReadToEndAsync(req.HttpContext.RequestAborted);

        var request = new InboundRequest(
            body,
            req.ContentType,
            req.Headers["X-Message-ID"].ToString(),
            req.Headers["SOAPAction"].ToString());

        var result = await inboundService.HandleAsync(request, req.HttpContext.RequestAborted);
        return result.ToActionResult();
    }
}
