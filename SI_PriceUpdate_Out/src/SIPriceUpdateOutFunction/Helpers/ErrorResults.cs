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

    public static IActionResult InvalidInboundMessage(bool isSoap, string reason, string requestBody)
    {
        if (isSoap)
        {
            return new ContentResult
            {
                StatusCode = 500,
                Content = SoapEnvelopeHelper.CreateSoapFault(requestBody, "Server", "Invalid XML message."),
                ContentType = SoapEnvelopeHelper.GetSoapFaultContentType(requestBody)
            };
        }

        return new ContentResult
        {
            StatusCode = 500,
            Content = "Invalid XML message.",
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
                ContentType = SoapEnvelopeHelper.GetSoapFaultContentType(requestBody)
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
                ContentType = SoapEnvelopeHelper.GetSoapFaultContentType(requestBody)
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