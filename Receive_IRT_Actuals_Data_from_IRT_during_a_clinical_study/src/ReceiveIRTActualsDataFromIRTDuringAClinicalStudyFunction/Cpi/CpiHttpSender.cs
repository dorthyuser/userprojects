using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ReceiveIRTActualsDataFromIRTDuringAClinicalStudyFunction;

/// <summary>
/// CPI's HTTPS sender adapter on an HTTP-triggered function: the request becomes the exchange, the exchange becomes
/// the answer. As in CPI: the body as received (its bytes, read as text with the charset its Content-Type names, else
/// UTF-8); the request headers the integration flow's runtime configuration
/// allows become message headers, Content-Type always ("Allowed Header(s)", SAP's Specify the Runtime Configuration:
/// pipe-separated names, each a regular expression, or a single * for all);
/// CamelHttpMethod, CamelHttpUrl, CamelHttpQuery, CamelServletContextPath and CamelHttpPath are set, as SAP lists them
/// (no CamelHttpUri: it would redirect an HTTP receiver). The answer's status is the
/// CamelHttpResponseCode header when set (200 otherwise), its content type the Content-Type header; a body of bytes
/// (a ZIP file, the request's own body) is answered byte for byte.
/// Not documented by SAP, so chosen here and listed as a point to confirm with recorded messages: no other message
/// header is returned to the sender. The function's own key (the x-functions-key header, the code query parameter) is
/// Azure's login and never enters the message, as CPI never saw it. Added by the build: never write or change it.
/// </summary>
public static class CpiHttpSender
{
    // Azure Functions' own key, Azure's login to the function: the x-functions-key header or the code query parameter
    private const string FunctionKeyHeader = "x-functions-key";
    private const string FunctionKeyParameter = "code";

    /// <param name="contextPath">the HTTPS sender's address as configured in CPI (e.g. "/orders" or "/orders/*")</param>
    public static async Task<CpiExchange> ToExchangeAsync(HttpRequest request, string? allowedHeaders, CancellationToken cancellationToken, string? contextPath = null)
    {
        using var buffer = new MemoryStream();
        await request.Body.CopyToAsync(buffer, cancellationToken);
        var exchange = new CpiExchange(string.Empty);
        exchange.SetReceivedBody(buffer.ToArray(), request.ContentType);
        // A sender's own "camel..." headers are removed even when allowed (SAP: HTTPS Sender Adapter). The function's own
        // key (x-functions-key header, code query parameter) is Azure's login, not the message: CPI never saw it, and as
        // a header or in CamelHttpQuery a receiver would send it on
        foreach (var (name, values) in request.Headers)
        {
            if (Allowed(name, allowedHeaders) && !name.StartsWith("camel", StringComparison.OrdinalIgnoreCase) && !IsFunctionKey(name, FunctionKeyHeader))
            {
                exchange.Headers[name] = values.ToString();
            }
        }

        // Query parameters become headers too, when allowed (SAP: "Additional incoming request headers and URL
        // parameters can be added to exchange headers ... define these ... in Allowed Headers"); a query parameter and a
        // header of the same name: the query is appended to the header
        foreach (var (name, values) in request.Query)
        {
            if (Allowed(name, allowedHeaders) && !name.StartsWith("camel", StringComparison.OrdinalIgnoreCase) && !IsFunctionKey(name, FunctionKeyParameter))
            {
                var value = values.ToString();
                exchange.Headers[name] = exchange.Headers.TryGetValue(name, out var existing) && !string.IsNullOrEmpty(existing) ? $"{existing},{value}" : value;
            }
        }

        if (!string.IsNullOrEmpty(request.ContentType))
        {
            exchange.Headers["Content-Type"] = request.ContentType;
        }

        // The headers SAP's HTTPS sender adds (CamelHttpUri is NOT one of them: set, it would redirect an HTTP receiver)
        exchange.Headers["CamelHttpMethod"] = request.Method;
        exchange.Headers["CamelHttpUrl"] = $"{request.Scheme}://{request.Host}{request.PathBase}{request.Path}";
        if (request.QueryString.HasValue)
        {
            // The query as sent, without the function's key
            var query = string.Join('&', request.QueryString.Value!.TrimStart('?').Split('&')
                .Where(part => !IsFunctionKey(Uri.UnescapeDataString(part.Split('=', 2)[0].Replace('+', ' ')), FunctionKeyParameter)));
            if (query.Length > 0)
            {
                exchange.Headers["CamelHttpQuery"] = query;
            }
        }

        // CamelServletContextPath: the sender's address; CamelHttpPath: what follows it on an address ending in /*
        if (!string.IsNullOrEmpty(contextPath))
        {
            exchange.Headers["CamelServletContextPath"] = contextPath;
            var fixedPart = "/http" + contextPath.TrimEnd('*').TrimEnd('/');
            var path = request.Path.Value ?? string.Empty;
            if (contextPath.EndsWith("/*", StringComparison.Ordinal) && path.StartsWith(fixedPart, StringComparison.OrdinalIgnoreCase))
            {
                exchange.Headers["CamelHttpPath"] = path[fixedPart.Length..].TrimStart('/');
            }
        }

        return exchange;
    }

    public static IActionResult ToResult(CpiExchange exchange)
    {
        var status = int.TryParse(exchange.Header("CamelHttpResponseCode"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var code) && code is >= 100 and <= 599 ? code : 200;
        if (status == 204)
        {
            return new StatusCodeResult(204);
        }

        return exchange.IsBinary
            ? new CpiBytesResult(status, exchange.BodyBytes, exchange.Header("Content-Type"))
            : new ContentResult { StatusCode = status, Content = exchange.Body, ContentType = exchange.Header("Content-Type") };
    }

    private static bool IsFunctionKey(string name, string key) => string.Equals(name, key, StringComparison.OrdinalIgnoreCase);

    private static bool Allowed(string name, string? list)
    {
        if (string.IsNullOrWhiteSpace(list))
        {
            return false;
        }

        foreach (var entry in list.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (entry == "*")
            {
                return true;
            }

            // Each entry is a regular expression for the whole header name (HTTP header names ignore case)
            if (Regex.IsMatch(name, $"^(?:{entry})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>An answer of bytes, sent as they are (a body of bytes: a ZIP file, a received body passed on).</summary>
public sealed class CpiBytesResult(int statusCode, byte[] body, string? contentType) : IActionResult
{
    public async Task ExecuteResultAsync(ActionContext context)
    {
        var response = context.HttpContext.Response;
        response.StatusCode = statusCode;
        if (!string.IsNullOrEmpty(contentType))
        {
            response.ContentType = contentType;
        }

        response.ContentLength = body.Length;
        await response.Body.WriteAsync(body, context.HttpContext.RequestAborted);
    }
}
