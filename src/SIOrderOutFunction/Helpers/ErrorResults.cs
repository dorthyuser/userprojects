using Microsoft.AspNetCore.Mvc;

namespace SIOrderOutFunction;

public static class ErrorResults
{
    public static IActionResult Unexpected()
    {
        return new ContentResult
        {
            StatusCode = 500,
            Content = SoapEnvelopeHelper.CreateSoap11Fault("Unexpected error."),
            ContentType = "text/xml; charset=utf-8"
        };
    }
}