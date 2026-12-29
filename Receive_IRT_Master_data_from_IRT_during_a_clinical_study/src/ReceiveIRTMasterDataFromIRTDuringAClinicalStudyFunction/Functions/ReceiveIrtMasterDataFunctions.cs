using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace ReceiveIRTMasterDataFromIRTDuringAClinicalStudyFunction;

public sealed class ReceiveIrtMasterDataFunctions(IReceiveIrtMasterDataService service)
{
    [Function("ReceiveIrtMasterData")]
    public async Task<IActionResult> ReceiveIrtMaster(
        [HttpTrigger(AuthorizationLevel.Function, "get", "post", "put", "patch", "delete", Route = "http/irtMaster")] HttpRequest req)
    {
        var ct = req.HttpContext.RequestAborted;
        var exchange = await CpiHttpSender.ToExchangeAsync(req, "", ct, "/irtMaster");
        await service.ProcessAsync(exchange, ct);
        return CpiHttpSender.ToResult(exchange);
    }
}
