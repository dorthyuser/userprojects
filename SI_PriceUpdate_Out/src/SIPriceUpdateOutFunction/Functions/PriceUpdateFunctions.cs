using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace SIPriceUpdateOutFunction;

public sealed class PriceUpdateFunctions(IInboundService inboundService)
{
    [Function("ReceivePriceUpdate")]
    public async Task<IActionResult> ReceiveAsync(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "BS_ERP/SI_PriceUpdate_Out")] HttpRequest req)
    {
        using var reader = new StreamReader(req.Body);
        var body = await reader.ReadToEndAsync(req.HttpContext.RequestAborted);
        var cancellationToken = req.HttpContext.RequestAborted;

        var result = await inboundService.HandleAsync(
            body,
            req.ContentType,
            req.Headers["X-Message-ID"].ToString(),
            req.Headers["SOAPAction"].ToString(),
            cancellationToken);

        if (result.StatusCode == 204)
        {
            return new StatusCodeResult(204);
        }

        return new ContentResult
        {
            StatusCode = result.StatusCode,
            Content = result.Body,
            ContentType = result.ContentType
        };
    }
}