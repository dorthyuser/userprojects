using System.IO;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace SIPriceUpdateOutFunction;

public sealed class PriceUpdateFunctions(IInboundService inboundService, ILogger<PriceUpdateFunctions> logger)
{
    [Function("ReceivePriceUpdate")]
    public async Task<IActionResult> ReceiveAsync(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "BS_ERP/SI_PriceUpdate_Out")] HttpRequest req)
    {
        logger.LogInformation("Received price update request.");

        using var reader = new StreamReader(req.Body);
        var body = await reader.ReadToEndAsync(req.HttpContext.RequestAborted);
        var messageIdHeader = req.Headers["X-Message-ID"].ToString();
        var soapActionHeader = req.Headers["SOAPAction"].ToString();

        return await inboundService.HandleAsync(body, messageIdHeader, soapActionHeader, req.HttpContext.RequestAborted);
    }
}
