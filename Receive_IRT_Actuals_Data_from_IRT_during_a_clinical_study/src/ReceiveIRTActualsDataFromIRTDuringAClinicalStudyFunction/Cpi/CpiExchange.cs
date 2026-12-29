using System.Text;

namespace ReceiveIRTActualsDataFromIRTDuringAClinicalStudyFunction;

/// <summary>
/// One message as SAP Cloud Integration (CPI) holds it while an integration flow runs: the body, the message headers
/// and the exchange properties. Headers are case-insensitive (CPI runs on Apache Camel, whose headers are); exchange
/// properties are case-sensitive, as Camel's are.
/// The body is text or bytes, as in Camel: an adapter's body and the output of the ZIP, GZIP and Base64 steps are bytes,
/// passed on unchanged (a ZIP file stays a ZIP file); a step that sets text makes it text. Bytes are read as text when a
/// step asks for text — with the CamelCharsetName property's charset, else UTF-8 (Camel's default on CPI); a body an
/// adapter received with the charset its Content-Type names. Added by the build: never write or change it.
/// </summary>
public sealed class CpiExchange
{
    private static readonly UTF8Encoding Utf8 = new(false);

    // Charsets beyond UTF-8 and Latin-1 (windows-1252, ...) come from .NET's code pages
    static CpiExchange() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    private string? _text;
    private byte[]? _bytes;
    private bool _received;
    private string? _receivedContentType;

    public CpiExchange(string body, string? messageId = null)
    {
        _text = body ?? string.Empty;
        MessageId = string.IsNullOrEmpty(messageId) ? Guid.NewGuid().ToString("N") : messageId;
    }

    /// <summary>The message's own id (CPI's message processing log id plays this part): logs, data store entries.</summary>
    public string MessageId { get; }

    /// <summary>The message body as text (CPI's ${in.body}); setting it makes the body text.</summary>
    public string Body
    {
        get => _text ??= _received ? TextOfReceived(_bytes!, _receivedContentType) : CharsetOf(this).GetString(_bytes!);
        set
        {
            _text = value ?? string.Empty;
            _bytes = null;
            _received = false;
            _receivedContentType = null;
        }
    }

    /// <summary>
    /// The message body as bytes (a script's message.getBody(byte[]) / getBody(InputStream)): the bytes it holds; a text
    /// body in the CamelCharsetName property's charset, else UTF-8 (Camel's conversion). Setting it makes the body bytes
    /// (a script's message.setBody(byte[])).
    /// </summary>
    public byte[] BodyBytes
    {
        get => _bytes ?? CharsetOf(this).GetBytes(_text ?? string.Empty);
        set
        {
            _bytes = value ?? [];
            _text = null;
            _received = false;
            _receivedContentType = null;
        }
    }

    /// <summary>Whether the body holds bytes (an adapter's body, a ZIP / GZIP / Base64 step's output) rather than text.</summary>
    public bool IsBinary => _bytes is not null;

    /// <summary>
    /// A body as an adapter received it: the bytes as they came; read as text with the charset its Content-Type names,
    /// else as its byte order mark says, else UTF-8 (the byte order mark is not part of the text).
    /// </summary>
    public void SetReceivedBody(byte[] bytes, string? contentType)
    {
        _bytes = bytes ?? [];
        _text = null;
        _received = true;
        _receivedContentType = contentType;
    }

    /// <summary>
    /// A copy of the message, as Camel gives each Multicast branch: the same body (text or bytes), headers, properties
    /// and message id; changes to the copy stay in the copy.
    /// </summary>
    public CpiExchange Copy()
    {
        var copy = new CpiExchange(string.Empty, MessageId)
        {
            _text = _text,
            _bytes = _bytes is null ? null : (byte[])_bytes.Clone(),
            _received = _received,
            _receivedContentType = _receivedContentType
        };
        foreach (var (name, value) in Headers)
        {
            copy.Headers[name] = value;
        }

        foreach (var (name, value) in Properties)
        {
            copy.Properties[name] = value;
        }

        return copy;
    }

    /// <summary>Message headers (CPI's ${header.name}): case-insensitive.</summary>
    public IDictionary<string, string?> Headers { get; } = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Exchange properties (CPI's ${property.name}): case-sensitive.</summary>
    public IDictionary<string, object?> Properties { get; } = new Dictionary<string, object?>(StringComparer.Ordinal);

    /// <summary>A header's value, or null.</summary>
    public string? Header(string name) => Headers.TryGetValue(name, out var value) ? value : null;

    /// <summary>A property's value as text, or null.</summary>
    public string? Property(string name) => Properties.TryGetValue(name, out var value) ? value?.ToString() : null;

    /// <summary>
    /// The value of a header or exchange property with this name, as an XSLT mapping parameter receives it in CPI:
    /// the header first, then the property; null when neither exists.
    /// </summary>
    public string? HeaderOrProperty(string name) => Header(name) ?? Property(name);

    /// <summary>
    /// Received bytes as text, as .NET's HTTP readers read them: the Content-Type's charset (its byte order mark
    /// skipped), else the byte order mark's encoding, else UTF-8.
    /// </summary>
    public static string TextOfReceived(byte[] bytes, string? contentType)
    {
        var declared = CharsetName(contentType);
        if (declared is not null)
        {
            Encoding encoding;
            try
            {
                encoding = Encoding.GetEncoding(declared);
            }
            catch (ArgumentException e)
            {
                throw new InvalidOperationException($"The character set {declared} in the Content-Type {contentType} is not known", e);
            }

            var preamble = encoding.GetPreamble();
            var skip = preamble.Length > 0 && bytes.AsSpan().StartsWith(preamble) ? preamble.Length : 0;
            return encoding.GetString(bytes, skip, bytes.Length - skip);
        }

        var (bom, length) = bytes switch
        {
            [0xEF, 0xBB, 0xBF, ..] => (Encoding.UTF8, 3),
            [0xFF, 0xFE, 0x00, 0x00, ..] => (Encoding.UTF32, 4),
            [0x00, 0x00, 0xFE, 0xFF, ..] => (new UTF32Encoding(true, true), 4),
            [0xFF, 0xFE, ..] => (Encoding.Unicode, 2),
            [0xFE, 0xFF, ..] => (Encoding.BigEndianUnicode, 2),
            _ => ((Encoding)Utf8, 0)
        };
        return bom.GetString(bytes, length, bytes.Length - length);
    }

    // The charset named in a Content-Type ("text/plain; charset=ISO-8859-1"), or null
    private static string? CharsetName(string? contentType)
    {
        foreach (var part in (contentType ?? string.Empty).Split(';').Skip(1))
        {
            var pair = part.Split('=', 2, StringSplitOptions.TrimEntries);
            if (pair.Length == 2 && pair[0].Equals("charset", StringComparison.OrdinalIgnoreCase) && pair[1].Trim('"') is { Length: > 0 } name)
            {
                return name;
            }
        }

        return null;
    }

    // Camel's charset for text ↔ bytes: the CamelCharsetName property, else UTF-8
    private static Encoding CharsetOf(CpiExchange exchange)
    {
        if (exchange.Property("CamelCharsetName") is not { Length: > 0 } name)
        {
            return Utf8;
        }

        try
        {
            return Encoding.GetEncoding(name);
        }
        catch (ArgumentException e)
        {
            throw new InvalidOperationException($"The charset {name} in the CamelCharsetName property is not known", e);
        }
    }
}

/// <summary>
/// A receiver answered with an error status, or could not be reached: the integration flow's exception subprocess
/// runs, as in CPI. The receiver's body is kept for the log only. Added by the build: never write or change it.
/// </summary>
public sealed class ReceiverCallException(int statusCode, string message, string responseBody) : Exception(message)
{
    public int StatusCode { get; } = statusCode;

    public string ResponseBody { get; } = responseBody;
}
