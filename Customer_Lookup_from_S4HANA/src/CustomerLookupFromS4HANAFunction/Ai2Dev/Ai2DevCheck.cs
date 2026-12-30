// The flow's check after a deploy (added by AI2Dev to a branch with the deploy pipeline — not part of the migrated
// flow; the build's template, never the model's): can this app reach what it calls? It asks from inside Azure, through
// the app's own network and outbound IP, as the flow's calls go — AI2DEV_CHECK_TARGETS names the app settings:
//   system  a system's address: a GET without a login — no message, nothing a system would process or keep
//   token   an OAuth2 client credential: one access token asked for, never shown or used
//   flow    another migrated flow this one calls (ProcessDirect): its app's check, with the key this app has
// The answer names each host and what happened — the HTTP status, or why there was none — never a key, a password or a
// user. A setting that holds no web address (a path, an expression) is left out. Called by the workflow with the app's
// function key; "self=true" answers at once: this app runs and accepts the key.
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace Ai2Dev.Checks;

public sealed class Ai2DevCheck
{
    private static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        ConnectTimeout = TimeSpan.FromSeconds(10)
    })
    {
        Timeout = TimeSpan.FromSeconds(20)
    };
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    [Function("Ai2DevCheck")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "ai2dev/check")] HttpRequest request)
    {
        if (request.Query["self"] == "true")
        {
            return new OkObjectResult(Array.Empty<CheckResult>());
        }

        var targets = JsonSerializer.Deserialize<List<CheckTarget>>(
            Environment.GetEnvironmentVariable("AI2DEV_CHECK_TARGETS") ?? "[]", Json) ?? [];
        var results = await Task.WhenAll(targets.Select(target => CheckAsync(target, request.HttpContext.RequestAborted)));
        return new OkObjectResult(results.Where(result => result is not null));
    }

    private static async Task<CheckResult?> CheckAsync(CheckTarget target, CancellationToken cancellationToken)
    {
        var address = Setting(target.Url)?.Trim();
        if (target.Kind == "token" && (string.IsNullOrEmpty(address) || string.IsNullOrEmpty(Setting(target.User)) || string.IsNullOrEmpty(Setting(target.Key))))
        {
            return new CheckResult(target.Kind, target.Name, null, null, "not set");
        }

        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return null;
        }

        try
        {
            using var message = MessageFor(target, uri);
            using var response = await Http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            return new CheckResult(target.Kind, target.Name, uri.Host, (int)response.StatusCode, null);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new CheckResult(target.Kind, target.Name, uri.Host, null, "timeout");
        }
        catch (HttpRequestException e)
        {
            return new CheckResult(target.Kind, target.Name, uri.Host, null, e.HttpRequestError.ToString());
        }
    }

    private static HttpRequestMessage MessageFor(CheckTarget target, Uri uri)
    {
        if (target.Kind == "flow")
        {
            var check = new HttpRequestMessage(HttpMethod.Get, $"{uri.ToString().TrimEnd('/')}/ai2dev/check?self=true");
            check.Headers.TryAddWithoutValidation("x-functions-key", Setting(target.Key));
            return check;
        }

        if (target.Kind != "token")
        {
            return new HttpRequestMessage(HttpMethod.Get, uri);
        }

        // As Cpi/OAuth2ClientCredentials.cs asks for the token
        var user = Setting(target.User) ?? string.Empty;
        var secret = Setting(target.Key) ?? string.Empty;
        var form = new List<KeyValuePair<string, string>> { new("grant_type", "client_credentials") };
        if (Setting(target.Scope) is { Length: > 0 } scope)
        {
            form.Add(new("scope", scope));
        }

        var token = new HttpRequestMessage(HttpMethod.Post, uri);
        if (bool.TryParse(Setting(target.InHeader), out var inHeader) && inHeader)
        {
            token.Headers.Authorization = new AuthenticationHeaderValue(
                "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Uri.EscapeDataString(user)}:{Uri.EscapeDataString(secret)}")));
        }
        else
        {
            form.Add(new("client_id", user));
            form.Add(new("client_secret", secret));
        }

        token.Content = new FormUrlEncodedContent(form);
        return token;
    }

    private static string? Setting(string? name) => string.IsNullOrEmpty(name) ? null : Environment.GetEnvironmentVariable(name);

    private sealed record CheckTarget(string Kind, string Name, string Url, string? User, string? Key, string? Scope, string? InHeader);

    private sealed record CheckResult(string Kind, string Name, string? Host, int? Status, string? Error);
}
