using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace ReceiveIRTActualsDataFromIRTDuringAClinicalStudyFunction;

public sealed class ReceiveIrtActualsDataFromIrtDuringAClinicalStudyFunctions(IReceiveIrtActualsDataFromIrtDuringAClinicalStudyService service)
{
    [Function("ReceiveIrtActualsDataFromIrtDuringAClinicalStudy")]
    public async Task<IActionResult> ReceiveIrtActualsDataFromIrtDuringAClinicalStudy(
        [HttpTrigger(AuthorizationLevel.Function, "get", "post", "put", "patch", "delete", Route = "http/irtactual")] HttpRequest req)
    {
        var exchange = await CpiHttpSender.ToExchangeAsync(req, "", req.HttpContext.RequestAborted, "/irtactual");
        await service.ProcessAsync(exchange, req.HttpContext.RequestAborted);
        return CpiHttpSender.ToResult(exchange);
    }
}
