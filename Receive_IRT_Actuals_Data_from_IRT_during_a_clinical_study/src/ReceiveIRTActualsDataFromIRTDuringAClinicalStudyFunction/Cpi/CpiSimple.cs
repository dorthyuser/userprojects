using System.Text;

namespace ReceiveIRTActualsDataFromIRTDuringAClinicalStudyFunction;

/// <summary>
/// CPI's Camel Simple expressions (a Content Modifier "expression" entry or body, a Write Variables "expression", an
/// adapter's address or query with ${...}), as Apache Camel evaluates them (checked against Camel 2.24 and 3.14):
///   - the text outside ${...} is kept exactly — quotes too: '100' stays '100';
///   - an expression that is one function only gives that value, null when it is missing; inside text a missing
///     value is written as nothing;
///   - functions: header.x / headers.x / in.header.x / in.headers.x, property.x / exchangeProperty.x, body / in.body /
///     bodyAs(String), date:now[:Java pattern] (CPI runs in UTC), date-with-timezone:now:zone:pattern,
///     exception.message / exception.stacktrace / exception, exchangeId, null. Any other function fails — never
///     guessed.
/// Added by the build: never write or change it.
/// </summary>
public static class CpiSimple
{
    public static string? Evaluate(string expression, CpiExchange exchange)
    {
        ArgumentNullException.ThrowIfNull(exchange);
        var text = expression ?? string.Empty;
        // One function only: its value as it is (null when missing)
        if (text.StartsWith("${", StringComparison.Ordinal) && text.IndexOf('}') == text.Length - 1 && text.IndexOf("${", 2, StringComparison.Ordinal) < 0)
        {
            return Function(text[2..^1], exchange);
        }

        var output = new StringBuilder();
        for (var i = 0; i < text.Length;)
        {
            var start = text.IndexOf("${", i, StringComparison.Ordinal);
            if (start < 0)
            {
                output.Append(text, i, text.Length - i);
                break;
            }

            var end = text.IndexOf('}', start + 2);
            if (end < 0)
            {
                throw new FormatException($"The Simple expression \"{text}\" has a ${{ without its }}");
            }

            output.Append(text, i, start - i);
            output.Append(Function(text[(start + 2)..end], exchange));
            i = end + 1;
        }

        return output.ToString();
    }

    private static string? Function(string function, CpiExchange exchange)
    {
        var f = function.Trim();
        if (f.Contains("${", StringComparison.Ordinal))
        {
            throw new NotSupportedException($"A nested Simple function (${{{f}}}) is not supported here");
        }

        foreach (var prefix in new[] { "in.headers.", "in.header.", "headers.", "header." })
        {
            if (f.StartsWith(prefix, StringComparison.Ordinal))
            {
                return exchange.Header(f[prefix.Length..]);
            }
        }

        foreach (var prefix in new[] { "exchangeProperty.", "property." })
        {
            if (f.StartsWith(prefix, StringComparison.Ordinal))
            {
                return exchange.Property(f[prefix.Length..]);
            }
        }

        switch (f)
        {
            case "body":
            case "in.body":
            case "bodyAs(String)":
            case "bodyAs(java.lang.String)":
                return exchange.Body;
            case "null":
                return null;
            case "exchangeId":
                return exchange.MessageId;
            case "exception":
                return Caught(exchange)?.ToString();
            case "exception.message":
                return Caught(exchange)?.Message;
            case "exception.stacktrace":
                return Caught(exchange)?.ToString();
            case "date:now":
                // Java's Date.toString()
                return JavaCompat.FormatDate(DateTimeOffset.UtcNow, "EEE MMM dd HH:mm:ss zzz yyyy");
        }

        if (f.StartsWith("date:now:", StringComparison.Ordinal))
        {
            return JavaCompat.FormatDate(DateTimeOffset.UtcNow, f["date:now:".Length..]);
        }

        if (f.StartsWith("date-with-timezone:now:", StringComparison.Ordinal))
        {
            var rest = f["date-with-timezone:now:".Length..];
            var colon = rest.IndexOf(':');
            if (colon <= 0)
            {
                throw new FormatException($"${{{f}}} needs a time zone and a pattern");
            }

            var zone = TimeZoneInfo.FindSystemTimeZoneById(rest[..colon]);
            return JavaCompat.FormatDate(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone), rest[(colon + 1)..]);
        }

        throw new NotSupportedException($"The Simple function ${{{f}}} is not supported here");
    }

    private static Exception? Caught(CpiExchange exchange) =>
        exchange.Properties.TryGetValue("CamelExceptionCaught", out var value) ? value as Exception : null;
}
