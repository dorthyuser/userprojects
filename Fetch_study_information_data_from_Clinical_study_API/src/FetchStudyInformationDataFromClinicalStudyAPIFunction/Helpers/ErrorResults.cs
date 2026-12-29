using Microsoft.AspNetCore.Mvc;

namespace FetchStudyInformationDataFromClinicalStudyAPIFunction;

public static class ErrorResults
{
    public static IActionResult Unexpected()
    {
        return new ContentResult
        {
            StatusCode = 500,
            Content = "An unexpected error occurred.",
            ContentType = "text/plain"
        };
    }
}
