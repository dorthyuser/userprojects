using Microsoft.AspNetCore.Mvc;

namespace SICustomerLookupOutFunction;

public static class ErrorResults
{
    public static IActionResult Unexpected()
    {
        return new ContentResult
        {
            StatusCode = 500,
            ContentType = "text/plain; charset=utf-8",
            Content = "Unexpected processing error."
        };
    }
}
