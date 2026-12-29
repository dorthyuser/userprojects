using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace FetchStudyInformationDataFromClinicalStudyAPIFunction;

public sealed class FetchStudyInformationDataFromClinicalStudyApiFunctions(IFetchStudyInformationDataFromClinicalStudyApiService service)
{
    [Function("FetchStudyInformationDataFromClinicalStudyApi")]
    public async Task<IActionResult> FetchStudyInformation(
        [HttpTrigger(AuthorizationLevel.Function, "get", "post", "put", "patch", "delete", Route = "http/Study/Fetch")] HttpRequest req)
    {
        var exchange = await CpiHttpSender.ToExchangeAsync(req, "", req.HttpContext.RequestAborted, "/Study/Fetch");
        await service.ProcessAsync(exchange, req.HttpContext.RequestAborted);
        return CpiHttpSender.ToResult(exchange);
    }
}
