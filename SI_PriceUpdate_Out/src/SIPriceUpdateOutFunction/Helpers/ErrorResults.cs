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

    public static InboundResult PlainTextServerError(string message)
    {
        return InboundResult.WithBody(500, "text/plain", message);
    }

    public static InboundResult PlainTextBadRequest(string message)
    {
        return InboundResult.WithBody(400, "text/plain", message);
    }

    public static InboundResult SoapServerFault(string soapNamespace, string message)
    {
        return InboundResult.WithBody(500, "text/xml", SoapEnvelopeHelper.CreateSoapFault(soapNamespace, "Server", message));
    }

    public static InboundResult SoapClientFault(string soapNamespace, string message)
    {
        return InboundResult.WithBody(500, "text/xml", SoapEnvelopeHelper.CreateSoapFault(soapNamespace, "Client", message));
    }
}
