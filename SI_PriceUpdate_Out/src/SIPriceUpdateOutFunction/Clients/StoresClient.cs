using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SIPriceUpdateOutFunction;

public sealed class StoresClient(HttpClient httpClient, IOptions<ReceiverOptions> options, ILogger<StoresClient> logger) : IStoresClient
{
    public async Task<ReceiverResponse> SubmitAsync(string body, string messageId, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, string.Empty);
            request.Headers.Add("X-Message-ID", messageId);
            request.Headers.TryAddWithoutValidation("SOAPAction", options.Value.SoapAction);

            var envelope = SoapEnvelopeHelper.WrapSoap11Body(body);
            var content = new StringContent(envelope, Encoding.UTF8);
            content.Headers.ContentType = MediaTypeHeaderValue.Parse("text/xml");
            content.Headers.ContentType.CharSet = "utf-8";
            request.Content = content;

            var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.Value.User}:{options.Value.Password}"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);

            using var response = await httpClient.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            var contentType = response.Content.Headers.ContentType?.ToString() ?? string.Empty;

            logger.LogInformation("System {System} operation {Operation} answered with status {StatusCode}", "BS_STORES", "SubmitAsync", (int)response.StatusCode);

            return new ReceiverResponse((int)response.StatusCode, contentType, responseBody);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "System {System} operation {Operation} failed", "BS_STORES", "SubmitAsync");
            throw;
        }
    }
}
