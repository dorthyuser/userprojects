using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace ReceiveIRTActualsDataFromIRTDuringAClinicalStudyFunction;

/// <summary>
/// The settings of one CPI "OAuth2 Client Credentials" security material: the token service URL, the client id and
/// secret, the scope, and whether the client's id and secret go in the body or in a Basic header. In Azure each value
/// is an app setting (the secret a Key Vault reference). Added by the build: never write or change it.
/// </summary>
public sealed record OAuth2ClientCredential(string TokenUrl, string ClientId, string ClientSecret, string? Scope = null, bool CredentialsInHeader = false);

/// <summary>
/// Access tokens of the client credentials grant, kept until a minute before they expire. Registered as a singleton
/// with its own HttpClient (services.AddHttpClient&lt;OAuth2TokenClient&gt;()). Added by the build: never write or change it.
/// </summary>
public sealed class OAuth2TokenClient(HttpClient http)
{
    // Shared by every instance: the HTTP client factory makes a new typed client per request (a real run, 18 Dec 2026)
    private static readonly ConcurrentDictionary<string, (string Token, DateTimeOffset Until)> tokens = new(StringComparer.Ordinal);
    private static readonly SemaphoreSlim gate = new(1, 1);

    public async Task<string> TokenAsync(OAuth2ClientCredential credential, CancellationToken cancellationToken)
    {
        var key = $"{credential.TokenUrl}\n{credential.ClientId}\n{credential.Scope}";
        if (tokens.TryGetValue(key, out var cached) && cached.Until > DateTimeOffset.UtcNow)
        {
            return cached.Token;
        }

        await gate.WaitAsync(cancellationToken);
        try
        {
            if (tokens.TryGetValue(key, out cached) && cached.Until > DateTimeOffset.UtcNow)
            {
                return cached.Token;
            }

            var form = new List<KeyValuePair<string, string>> { new("grant_type", "client_credentials") };
            if (!string.IsNullOrEmpty(credential.Scope))
            {
                form.Add(new("scope", credential.Scope));
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, credential.TokenUrl);
            if (credential.CredentialsInHeader)
            {
                var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Uri.EscapeDataString(credential.ClientId)}:{Uri.EscapeDataString(credential.ClientSecret)}"));
                request.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);
            }
            else
            {
                form.Add(new("client_id", credential.ClientId));
                form.Add(new("client_secret", credential.ClientSecret));
            }

            request.Content = new FormUrlEncodedContent(form);
            using var response = await http.SendAsync(request, cancellationToken);
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new ReceiverCallException((int)response.StatusCode, "The token service refused the client credentials", string.Empty);
            }

            using var json = JsonDocument.Parse(text);
            var token = json.RootElement.TryGetProperty("access_token", out var t) ? t.GetString() : null;
            if (string.IsNullOrEmpty(token))
            {
                throw new ReceiverCallException((int)response.StatusCode, "The token service answered without an access token", string.Empty);
            }

            var seconds = json.RootElement.TryGetProperty("expires_in", out var e) && e.TryGetInt32(out var s) ? s : 300;
            tokens[key] = (token, DateTimeOffset.UtcNow.AddSeconds(Math.Max(0, seconds - 60)));
            return token;
        }
        finally
        {
            gate.Release();
        }
    }
}
