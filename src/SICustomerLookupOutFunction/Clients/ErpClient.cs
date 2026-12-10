using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace SICustomerLookupOutFunction;

public class ErpClient(HttpClient httpClient, IOptions<ErpReceiverOptions> options, ILogger<ErpClient> logger) : IErpClient
{
    private readonly ErpReceiverOptions _options = options.Value;

    public async Task<ReceiverResponse> LookupAsync(string messageBody, CancellationToken cancellationToken)
    {
        var soapEnvelope = SoapEnvelopeHelper.WrapSoap11(messageBody);

        using var request = new HttpRequestMessage(HttpMethod.Post, string.Empty);
        var content = new StringContent(soapEnvelope, Encoding.UTF8);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse("text/xml");
        content.Headers.ContentType.CharSet = "utf-8";
        request.Content = content;
        request.Headers.Add("SOAPAction", _options.SoapAction);

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            var responseContentType = response.Content.Headers.ContentType?.ToString() ?? "text/xml; charset=utf-8";

            return new ReceiverResponse
            {
                StatusCode = (int)response.StatusCode,
                ContentType = responseContentType,
                Body = responseBody
            };
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "ERP receiver call timed out.");
            throw new ReceiverCallException("The receiver call timed out.", exception);
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "ERP receiver call failed.");
            throw new ReceiverCallException("The receiver call failed.", exception);
        }
    }
}