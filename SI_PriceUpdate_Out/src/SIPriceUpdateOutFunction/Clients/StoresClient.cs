using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace SIPriceUpdateOutFunction;

public sealed class StoresClient(
    HttpClient httpClient,
    IOptions<StoresReceiverOptions> options,
    ILogger<StoresClient> logger) : IStoresClient
{
    public async Task<ReceiverResponse> SubmitAsync(string body, string messageId, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, string.Empty);
        var content = new StringContent(SoapEnvelopeHelper.WrapBody(body), Encoding.UTF8);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse("text/xml");
        content.Headers.ContentType.CharSet = "utf-8";
        request.Content = content;
        request.Headers.Add("SOAPAction", options.Value.SoapAction);
        request.Headers.Add("X-Message-ID", messageId);

        logger.LogInformation("Submitting price update message {MessageId} to stores receiver.", messageId);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        var contentType = response.Content.Headers.ContentType?.ToString() ?? "text/plain";

        return new ReceiverResponse((int)response.StatusCode, contentType, responseBody);
    }
}