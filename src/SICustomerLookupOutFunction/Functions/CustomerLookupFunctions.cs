using System.IO;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace SICustomerLookupOutFunction;

public class CustomerLookupFunctions(ICustomerLookupService customerLookupService, ILogger<CustomerLookupFunctions> logger)
{
    [Function("CustomerLookup")]
    public async Task<IActionResult> RunAsync(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "BS_CRM/SI_CustomerLookup_Out")] HttpRequest req)
    {
        using var reader = new StreamReader(req.Body);
        var body = await reader.ReadToEndAsync(req.HttpContext.RequestAborted);

        logger.LogInformation("Processing customer lookup request.");

        var result = await customerLookupService.ProcessAsync(
            body,
            req.ContentType,
            req.HttpContext.RequestAborted);

        return new ContentResult
        {
            StatusCode = result.StatusCode,
            Content = result.Body,
            ContentType = result.ContentType
        };
    }
}