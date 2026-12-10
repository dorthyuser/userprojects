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
    public async Task<ReceiverResponse> SubmitAsync(string body, string messageId, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var envelope = SoapEnvelopeHelper.WrapSoap11Body(body);

        using var request = new HttpRequestMessage(HttpMethod.Post, string.Empty);
        request.Headers.TryAddWithoutValidation("SOAPAction", settings.SoapAction);
        request.Headers.TryAddWithoutValidation("X-Message-ID", messageId);

        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{settings.User}:{settings.Password}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);

        var content = new StringContent(envelope, Encoding.UTF8);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse("text/xml");
        content.Headers.ContentType.CharSet = "utf-8";
        request.Content = content;

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            var responseContentType = response.Content.Headers.ContentType?.ToString() ?? "text/plain";

            return new ReceiverResponse((int)response.StatusCode, responseContentType, responseBody);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "SOAP receiver call failed for message {MessageId}.", messageId);
            throw;
        }
    }
}