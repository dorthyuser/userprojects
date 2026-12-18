// The interface's check after a deploy (added by AI2Dev to the Bicep deploy's branch — not part of the migrated
// interface; the build's template, never the model's): can this app reach each system it calls and log in there? It
// asks each receiver once, from inside Azure — through the app's own network and outbound IP, as the interface's calls
// go — with the receiver's address, user and password from the app settings (AI2DEV_CHECK_TARGETS names them). An
// HTTP receiver gets a GET on its address: no message, nothing a system would process or keep. Another address (SFTP,
// a database, a queue manager) only gets its port opened. The answer names each receiver's host and what happened —
// the HTTP status, or why there was none — never a password or a user. Called by .github/scripts/ai2dev-checks.sh with
// the app's function key.
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace Ai2Dev.Checks;

public sealed class Ai2DevCheck
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15);
    private static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        ConnectTimeout = TimeSpan.FromSeconds(10)
    })
    {
        Timeout = Wait
    };
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    [Function("Ai2DevCheck")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Function, "get", Route = "ai2dev/check")] HttpRequest request)
    {
        var targets = JsonSerializer.Deserialize<List<CheckTarget>>(
            Environment.GetEnvironmentVariable("AI2DEV_CHECK_TARGETS") ?? "[]", Json) ?? [];
        var results = new List<CheckResult>();
        foreach (var target in targets)
        {
            results.Add(await CheckAsync(target, request.HttpContext.RequestAborted));
        }
        return new OkObjectResult(results);
    }

    private static async Task<CheckResult> CheckAsync(CheckTarget target, CancellationToken cancellationToken)
    {
        var address = Setting(target.Url);
        if (string.IsNullOrWhiteSpace(address))
        {
            return new CheckResult(target.Name, null, null, "not set");
        }
        if (!Uri.TryCreate(address.Trim(), UriKind.Absolute, out var uri))
        {
            return new CheckResult(target.Name, null, null, "not an address");
        }
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            return await ConnectAsync(target.Name, uri, cancellationToken);
        }

        using var message = new HttpRequestMessage(HttpMethod.Get, uri);
        var user = Setting(target.User);
        var password = Setting(target.Password);
        if (!string.IsNullOrEmpty(user) && password is not null)
        {
            message.Headers.Authorization = new AuthenticationHeaderValue(
                "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{password}")));
        }
        try
        {
            using var response = await Http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            return new CheckResult(target.Name, uri.Host, (int)response.StatusCode, null);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new CheckResult(target.Name, uri.Host, null, "timeout");
        }
        catch (HttpRequestException e)
        {
            return new CheckResult(target.Name, uri.Host, null, e.HttpRequestError.ToString());
        }
    }

    // Not HTTP: whether the system's port answers from here (its login is the interface's own client's)
    private static async Task<CheckResult> ConnectAsync(string name, Uri uri, CancellationToken cancellationToken)
    {
        if (uri.Port <= 0 || string.IsNullOrEmpty(uri.Host))
        {
            return new CheckResult(name, uri.Host, null, "not checked");
        }
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Wait);
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(uri.Host, uri.Port, timeout.Token);
            return new CheckResult(name, $"{uri.Host}:{uri.Port}", null, "connected");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new CheckResult(name, $"{uri.Host}:{uri.Port}", null, "timeout");
        }
        catch (SocketException e)
        {
            return new CheckResult(name, $"{uri.Host}:{uri.Port}", null, e.SocketErrorCode.ToString());
        }
    }

    private static string? Setting(string? name) => string.IsNullOrEmpty(name) ? null : Environment.GetEnvironmentVariable(name);

    private sealed record CheckTarget(string Name, string Url, string? User, string? Password);

    private sealed record CheckResult(string Name, string? Host, int? Status, string? Error);
}
