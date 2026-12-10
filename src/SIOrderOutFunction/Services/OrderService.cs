using Microsoft.Extensions.Logging;
using System.Xml.Linq;

namespace SIOrderOutFunction;

public class OrderService(IErpClient erpClient, ILogger<OrderService> logger) : IOrderService
{
    public async Task<ProcessedResponse> ProcessAsync(string body, string? contentType, CancellationToken cancellationToken)
    {
        var isSoap = SoapEnvelopeHelper.IsSoapContentType(contentType);

        try
        {
            var requestMessage = isSoap
                ? SoapEnvelopeHelper.ExtractFirstBodyChild(body).ToString(SaveOptions.DisableFormatting)
                : XDocument.Parse(body).Root?.ToString(SaveOptions.DisableFormatting) ?? throw new InvalidOperationException("Request XML has no root element.");

            var mappedRequest = XsltMapping.Transform(
                "OrderToSalesOrder.xsl",
                requestMessage,
                new Dictionary<string, string>
                {
                    ["plant"] = "1000"
                });

            var receiverResponse = await erpClient.SubmitAsync(mappedRequest, cancellationToken);

            if (receiverResponse.StatusCode < 200 || receiverResponse.StatusCode > 299)
            {
                logger.LogError("ERP receiver returned error status code {StatusCode}.", receiverResponse.StatusCode);
                return CreateFailureResponse(isSoap, contentType, "Receiver call failed.");
            }

            var mappedResponse = XsltMapping.Transform(
                "SalesOrderResponseToConfirmation.xsl",
                receiverResponse.Body,
                null);

            if (isSoap)
            {
                var soapContentType = SoapEnvelopeHelper.GetSoapResponseContentType(contentType);
                var soapBody = SoapEnvelopeHelper.WrapBodyContent(mappedResponse, SoapVersion.Soap11);
                return new ProcessedResponse(200, soapContentType, soapBody);
            }

            return new ProcessedResponse(200, receiverResponse.ContentType, mappedResponse);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Order processing failed.");
            return CreateFailureResponse(isSoap, contentType, "Processing failed.");
        }
    }

    private static ProcessedResponse CreateFailureResponse(bool isSoap, string? requestContentType, string message)
    {
        if (isSoap)
        {
            var soapContentType = SoapEnvelopeHelper.GetSoapResponseContentType(requestContentType);
            var fault = SoapEnvelopeHelper.CreateSoap11Fault(message);
            return new ProcessedResponse(500, soapContentType, fault);
        }

        return new ProcessedResponse(500, "text/plain; charset=utf-8", "Unexpected error.");
    }
}