using Microsoft.AspNetCore.Mvc;

namespace SIPriceUpdateOutFunction;

public static class InboundResultExtensions
{
    public static IActionResult ToActionResult(this InboundResult result)
    {
        return result.Error switch
        {
            InboundErrorKind.None => new ContentResult
            {
                StatusCode = 200,
                Content = string.Empty,
                ContentType = "text/plain"
            },
            InboundErrorKind.InvalidXml => ErrorResults.InvalidXml(),
            InboundErrorKind.InvalidMessageId => ErrorResults.InvalidMessageId(),
            InboundErrorKind.QueueFailure => ErrorResults.QueueFailure(),
            _ => ErrorResults.Unexpected()
        };
    }
}
