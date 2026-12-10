using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;
using System.Text;

namespace SIOrderOutFunction;

public class ErpClient(HttpClient httpClient, IOptions<SalesOrderReceiverOptions> options, ILogger<ErpClient> logger) : IErpClient
{
    private readonly SalesOrderReceiverOptions _options = options.Value;

    public async Task<ReceiverResponse> SubmitAsync(string body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(new HttpMethod(_options.Method), string.Empty);

        var content = new StringContent(body, Encoding.UTF8);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse(_options.ContentType);
        content.Headers.ContentType.CharSet = "utf-8";
        request.Content = content;

        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.User}:{_options.Password}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            var responseContentType = response.Content.Headers.ContentType?.ToString() ?? "application/xml; charset=utf-8";

            return new ReceiverResponse((int)response.StatusCode, responseContentType, responseBody);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "ERP receiver call failed.");
            throw;
        }
    }
}