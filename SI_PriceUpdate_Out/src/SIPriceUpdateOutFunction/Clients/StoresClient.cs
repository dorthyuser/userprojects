using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace SIPriceUpdateOutFunction;

public sealed class StoresClient(HttpClient httpClient, IOptions<StoresReceiverOptions> options, ILogger<StoresClient> logger) : IStoresClient
{
    private readonly StoresReceiverOptions _options = options.Value;

    public async Task<ReceiverResponse> SubmitAsync(string mappedMessage, string messageId, CancellationToken cancellationToken)
    {
        var envelope = SoapEnvelopeHelper.WrapSoap11Body(mappedMessage);

        using var request = new HttpRequestMessage(HttpMethod.Post, string.Empty);
        var content = new StringContent(envelope, Encoding.UTF8);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse("text/xml");
        content.Headers.ContentType.CharSet = "utf-8";
        request.Content = content;
        request.Headers.Add("SOAPAction", _options.SoapAction);
        request.Headers.Add("X-Message-ID", messageId);

        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.User}:{_options.Password}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        var responseContentType = response.Content.Headers.ContentType?.ToString() ?? string.Empty;

        logger.LogInformation("Submitted price update to stores with status {StatusCode} for message {MessageId}", (int)response.StatusCode, messageId);

        return new ReceiverResponse((int)response.StatusCode, responseContentType, responseBody);
    }
}