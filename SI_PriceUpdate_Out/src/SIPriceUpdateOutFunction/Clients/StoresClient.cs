using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace SIPriceUpdateOutFunction;

public sealed class StoresClient(HttpClient httpClient, IOptions<ReceiverOptions> options, ILogger<StoresClient> logger) : IStoresClient
{
    private readonly ReceiverOptions _options = options.Value;

    public async Task<ReceiverResponse> SubmitAsync(string mappedMessage, string messageId, CancellationToken cancellationToken)
    {
        var soapEnvelope = SoapEnvelopeHelper.WrapBody(mappedMessage);
        using var request = new HttpRequestMessage(HttpMethod.Post, string.Empty);

        var content = new StringContent(soapEnvelope, Encoding.UTF8);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse("text/xml");
        content.Headers.ContentType.CharSet = "utf-8";
        request.Content = content;
        request.Headers.Add("SOAPAction", _options.SoapAction);
        request.Headers.Add("X-Message-ID", messageId);

        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.User}:{_options.Password}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            var contentType = response.Content.Headers.ContentType?.ToString() ?? "text/plain";

            return new ReceiverResponse
            {
                StatusCode = (int)response.StatusCode,
                ContentType = contentType,
                Body = responseBody
            };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Failed to call stores receiver for message {MessageId}.", messageId);
            return new ReceiverResponse
            {
                StatusCode = 500,
                ContentType = "text/plain",
                Body = string.Empty
            };
        }
    }
}
