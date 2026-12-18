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

    public static IActionResult InvalidXml()
    {
        return new ContentResult
        {
            StatusCode = 500,
            Content = "Invalid XML message.",
            ContentType = "text/plain"
        };
    }

    public static IActionResult InvalidMessageId()
    {
        return new ContentResult
        {
            StatusCode = 400,
            Content = "Invalid X-Message-ID header.",
            ContentType = "text/plain"
        };
    }

    public static IActionResult QueueFailure()
    {
        return new ContentResult
        {
            StatusCode = 500,
            Content = "Failed to queue message.",
            ContentType = "text/plain"
        };
    }
}
