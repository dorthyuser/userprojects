using Microsoft.Extensions.Logging;

namespace SICustomerLookupOutFunction;

public class CustomerLookupService(IErpClient erpClient, ILogger<CustomerLookupService> logger) : ICustomerLookupService
{
    public async Task<ProcessingResult> ProcessAsync(string body, string? contentType, CancellationToken cancellationToken)
    {
        try
        {
            var requestMessage = XmlMessageHelper.ExtractInboundMessage(body, contentType);
            var mappedRequest = XsltMapping.Transform("CustomerLookupToCustomerRead.xsl", requestMessage, null);

            var receiverResponse = await erpClient.LookupAsync(mappedRequest, cancellationToken);

            if (receiverResponse.StatusCode < 200 || receiverResponse.StatusCode > 299)
            {
                logger.LogError("ERP receiver returned error status code {StatusCode}.", receiverResponse.StatusCode);
                return new ProcessingResult
                {
                    StatusCode = 500,
                    ContentType = "text/plain; charset=utf-8",
                    Body = "Unexpected processing error."
                };
            }

            var receiverMessage = SoapEnvelopeHelper.ExtractFirstBodyChild(receiverResponse.Body);
            var mappedResponse = XsltMapping.Transform("CustomerReadToLookupResult.xsl", receiverMessage, null);

            return new ProcessingResult
            {
                StatusCode = 200,
                ContentType = "application/xml; charset=utf-8",
                Body = mappedResponse
            };
        }
        catch (Exception exception) when (exception is InvalidOperationException || exception is System.Xml.XmlException)
        {
            logger.LogError(exception, "Customer lookup processing failed.");
            return new ProcessingResult
            {
                StatusCode = 500,
                ContentType = "text/plain; charset=utf-8",
                Body = "Unexpected processing error."
            };
        }
        catch (ReceiverCallException exception)
        {
            logger.LogError(exception, "ERP receiver call failed.");
            return new ProcessingResult
            {
                StatusCode = 500,
                ContentType = "text/plain; charset=utf-8",
                Body = "Unexpected processing error."
            };
        }
    }
}
