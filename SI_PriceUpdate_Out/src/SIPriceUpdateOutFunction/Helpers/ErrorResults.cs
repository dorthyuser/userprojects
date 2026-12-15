using Microsoft.AspNetCore.Mvc;

namespace SIPriceUpdateOutFunction;

public static class ErrorResults
{
    public static IActionResult Unexpected()
    {
        return new ContentResult
        {
            StatusCode = 500,
            Content = "Unexpected error.",
            ContentType = "text/plain"
        };
    }

    public static IActionResult InvalidRequest(string message)
    {
        return new ContentResult
        {
            StatusCode = 400,
            Content = message,
            ContentType = "text/plain"
        };
    }
}