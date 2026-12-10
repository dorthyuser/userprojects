using System.IO;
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

        var result = await inboundService.HandleAsync(
            body,
            req.ContentType,
            req.Headers["X-Message-ID"].ToString(),
            req.Headers["SOAPAction"].ToString(),
            req.HttpContext.RequestAborted);

        if (result.Accepted)
        {
            return new ContentResult
            {
                StatusCode = 200,
                Content = string.Empty,
                ContentType = "text/plain"
            };
        }

        return result.Reason switch
        {
            "InvalidMessageId" => ErrorResults.InvalidMessageId(result.IsSoap, result.RequestBody),
            "QueueFailure" => ErrorResults.QueueFailure(result.IsSoap, result.RequestBody),
            _ => ErrorResults.InvalidInboundMessage(result.IsSoap, result.Reason ?? "Invalid inbound message.", result.RequestBody)
        };
    }
}