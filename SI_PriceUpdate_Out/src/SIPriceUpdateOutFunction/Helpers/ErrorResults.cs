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

    public static IActionResult InvalidPayload(bool isSoap, string requestBody)
    {
        if (isSoap)
        {
            return new ContentResult
            {
                StatusCode = 500,
                Content = SoapEnvelopeHelper.CreateSoapFault(requestBody, "Server", "Invalid XML payload."),
                ContentType = SoapEnvelopeHelper.GetSoapResponseContentType(requestBody)
            };
        }

        return new ContentResult
        {
            StatusCode = 500,
            Content = "Invalid XML payload.",
            ContentType = "text/plain"
        };
    }

    public static IActionResult InvalidMessageId(bool isSoap, string requestBody)
    {
        if (isSoap)
        {
            return new ContentResult
            {
                StatusCode = 500,
                Content = SoapEnvelopeHelper.CreateSoapFault(requestBody, "Client", "Invalid X-Message-ID header."),
                ContentType = SoapEnvelopeHelper.GetSoapResponseContentType(requestBody)
            };
        }

        return new ContentResult
        {
            StatusCode = 400,
            Content = "Invalid X-Message-ID header.",
            ContentType = "text/plain"
        };
    }

    public static IActionResult QueueFailure(bool isSoap, string requestBody)
    {
        if (isSoap)
        {
            return new ContentResult
            {
                StatusCode = 500,
                Content = SoapEnvelopeHelper.CreateSoapFault(requestBody, "Server", "Message could not be queued."),
                ContentType = SoapEnvelopeHelper.GetSoapResponseContentType(requestBody)
            };
        }

        return new ContentResult
        {
            StatusCode = 500,
            Content = "Message could not be queued.",
            ContentType = "text/plain"
        };
    }
}