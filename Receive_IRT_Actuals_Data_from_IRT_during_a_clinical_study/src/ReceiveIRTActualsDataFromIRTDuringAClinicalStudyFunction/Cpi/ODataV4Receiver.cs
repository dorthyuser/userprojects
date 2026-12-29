using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;

namespace ReceiveIRTActualsDataFromIRTDuringAClinicalStudyFunction;

/// <summary>
/// The settings of one OData V4 receiver adapter, as the integration flow exports them (parameters filled in from the
/// app settings). Operation is the adapter's own value ("update", "Create(POST)", "Query(GET)", "Patch(PATCH)" ...);
/// Authentication: "None", "Basic" or "OAuth2ClientCredentials"; RequestHeaders / ResponseHeaders: "*" or a
/// list separated by | or , (the adapter's Request Headers / Response Headers fields). Added by the build: never write it.
/// </summary>
public sealed record ODataReceiverSettings(
    string ServiceAddress,
    string Operation,
    string ResourcePath,
    string? Query = null,
    string Authentication = "None",
    string? User = null,
    string? Password = null,
    OAuth2ClientCredential? OAuth2 = null,
    bool CsrfProtected = false,
    int TimeoutMinutes = 1,
    string RequestHeaders = "",
    string ResponseHeaders = "");

/// <summary>
/// CPI's OData V4 receiver adapter, as SAP documents it ("Configure the OData V4 Receiver Adapter"):
///   - Create(POST), Query/Read(GET), Update(PUT), Patch(PATCH), Delete(DELETE) on the resource path;
///   - before the call it reads the service's $metadata, which types the request: the XML payload
///     (&lt;EntitySet&gt;&lt;EntityType&gt;fields&lt;/EntityType&gt;&lt;/EntitySet&gt;) becomes the OData JSON body,
///     each field as its EDM type (numbers and booleans unquoted, xsi:nil="true" as null);
///   - the answer comes back as XML in the same shape, a null as xsi:nil="true";
///   - message headers named in Request Headers go to the service as HTTP headers ("*": all of them);
///     response headers named in Response Headers become message headers;
///   - CSRF protection fetches a token first; an error status makes the call fail (the exception subprocess runs).
/// Not documented by SAP, so chosen here and listed as a point to confirm with recorded messages: a 204 answer
/// leaves an empty body; a collection-valued field is written as repeated elements of its name; the answer's
/// Content-Type and Content-Length (the JSON on the wire) are not copied into the message headers.
/// Batch ($batch) and function imports are not in this client (the analysis refuses them before any code is written).
/// Added by the build: never write or change it.
/// </summary>
public sealed class ODataV4Receiver(HttpClient http, OAuth2TokenClient tokens, ILogger<ODataV4Receiver> logger)
{
    private const string Edm = "http://docs.oasis-open.org/odata/ns/edm";
    private const string Xsi = "http://www.w3.org/2001/XMLSchema-instance";
    private static readonly ConcurrentDictionary<string, EdmModel> Models = new(StringComparer.Ordinal);
    private static readonly XmlReaderSettings SafeReading = new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };

    // Headers never handed on as message headers: the transport's own, and CPI's internal ones
    private static readonly HashSet<string> NotForwarded = new(StringComparer.OrdinalIgnoreCase)
    {
        "Host", "Content-Length", "Content-Type", "Accept", "Authorization", "Cookie", "Connection", "Transfer-Encoding",
        "Expect", "Upgrade", "Proxy-Authorization", "TE", "Trailer", "Keep-Alive", "X-CSRF-Token", "OData-Version", "OData-MaxVersion"
    };

    /// <summary>Calls the service; the exchange's body and headers become the adapter's result, as in CPI.</summary>
    public async Task CallAsync(ODataReceiverSettings settings, CpiExchange exchange, CancellationToken cancellationToken)
    {
        var method = MethodOf(settings.Operation);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(Math.Max(1, settings.TimeoutMinutes)));
        var token = timeout.Token;

        var model = await ModelAsync(settings, token);
        var target = model.Resolve(settings.ResourcePath);
        using var request = new HttpRequestMessage(method, UrlOf(settings));
        await AuthorizeAsync(request, settings, token);
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.TryAddWithoutValidation("OData-Version", "4.0");
        foreach (var (name, value) in exchange.Headers)
        {
            if (value is not null && Allowed(name, settings.RequestHeaders) && !NotForwarded.Contains(name)
                && !name.StartsWith("Camel", StringComparison.OrdinalIgnoreCase) && !name.StartsWith("SAP", StringComparison.OrdinalIgnoreCase))
            {
                request.Headers.TryAddWithoutValidation(name, value);
            }
        }

        if (method == HttpMethod.Post || method == HttpMethod.Put || method == HttpMethod.Patch)
        {
            var json = EntityJson(exchange.Body, target, model);
            request.Content = new StringContent(json, Encoding.UTF8);
            request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse("application/json");
        }

        if (settings.CsrfProtected && method != HttpMethod.Get)
        {
            request.Headers.TryAddWithoutValidation("X-CSRF-Token", await CsrfTokenAsync(settings, token));
        }

        using var response = await http.SendAsync(request, token);
        var body = await response.Content.ReadAsStringAsync(token);
        var status = (int)response.StatusCode;
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("The OData service answered {Status} for {Method} {Resource}", status, method.Method, target.Set);
            throw new ReceiverCallException(status, $"The OData service answered {status}", body);
        }

        // The transport's own headers describe the JSON on the wire, not the XML the body becomes: never copied
        foreach (var header in response.Headers.Concat(response.Content.Headers))
        {
            if (Allowed(header.Key, settings.ResponseHeaders) && !NotForwarded.Contains(header.Key))
            {
                exchange.Headers[header.Key] = string.Join(",", header.Value);
            }
        }

        exchange.Headers["CamelHttpResponseCode"] = status.ToString(CultureInfo.InvariantCulture);
        exchange.Body = status == 204 || string.IsNullOrWhiteSpace(body) ? string.Empty : ResponseXml(body, target);
    }

    private static HttpMethod MethodOf(string operation)
    {
        var o = operation.ToLowerInvariant();
        if (o.Contains("patch")) return HttpMethod.Patch;
        if (o.Contains("post") || o.StartsWith("create", StringComparison.Ordinal)) return HttpMethod.Post;
        if (o.Contains("put") || o.StartsWith("update", StringComparison.Ordinal)) return HttpMethod.Put;
        if (o.Contains("delete")) return HttpMethod.Delete;
        if (o.Contains("get") || o.StartsWith("query", StringComparison.Ordinal) || o.StartsWith("read", StringComparison.Ordinal)) return HttpMethod.Get;
        throw new NotSupportedException($"The OData operation \"{operation}\" is not supported by this client");
    }

    private static string UrlOf(ODataReceiverSettings settings)
    {
        var url = $"{settings.ServiceAddress.TrimEnd('/')}/{settings.ResourcePath.TrimStart('/')}";
        return string.IsNullOrEmpty(settings.Query) ? url : $"{url}?{settings.Query.TrimStart('?')}";
    }

    // Header lists: names separated by | (SAP's docs) or by , (as SAP's own flows write them, e.g. the Amazon and IBP
    // packages — accepted 22 Dec 2026); a header name never holds either
    private static readonly char[] ListSeparators = ['|', ','];

    // "*" = every header; otherwise the names (a "*" inside a name matches anything)
    private static bool Allowed(string name, string list)
    {
        if (string.IsNullOrWhiteSpace(list)) return false;
        foreach (var entry in list.Split(ListSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (entry == "*") return true;
            var pattern = "^" + Regex.Escape(entry).Replace("\\*", ".*") + "$";
            if (Regex.IsMatch(name, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1))) return true;
        }

        return false;
    }

    private async Task AuthorizeAsync(HttpRequestMessage request, ODataReceiverSettings settings, CancellationToken token)
    {
        switch (settings.Authentication.Replace(" ", string.Empty).ToLowerInvariant())
        {
            case "none":
            case "":
                return;
            case "basic":
                var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{settings.User}:{settings.Password}"));
                request.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);
                return;
            case "oauth2clientcredentials":
                var credential = settings.OAuth2 ?? throw new InvalidOperationException("OAuth2 client credentials are not set for the OData receiver");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await tokens.TokenAsync(credential, token));
                return;
            default:
                throw new NotSupportedException($"The OData receiver's authentication \"{settings.Authentication}\" is not supported by this client");
        }
    }

    private async Task<string> CsrfTokenAsync(ODataReceiverSettings settings, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, settings.ServiceAddress.TrimEnd('/') + "/");
        await AuthorizeAsync(request, settings, token);
        request.Headers.TryAddWithoutValidation("X-CSRF-Token", "Fetch");
        using var response = await http.SendAsync(request, token);
        return response.Headers.TryGetValues("X-CSRF-Token", out var values) ? values.First() : throw new ReceiverCallException((int)response.StatusCode, "The OData service gave no CSRF token", string.Empty);
    }

    private async Task<EdmModel> ModelAsync(ODataReceiverSettings settings, CancellationToken token)
    {
        if (Models.TryGetValue(settings.ServiceAddress, out var cached)) return cached;
        using var request = new HttpRequestMessage(HttpMethod.Get, settings.ServiceAddress.TrimEnd('/') + "/$metadata");
        await AuthorizeAsync(request, settings, token);
        request.Headers.Accept.ParseAdd("application/xml");
        using var response = await http.SendAsync(request, token);
        var text = await response.Content.ReadAsStringAsync(token);
        if (!response.IsSuccessStatusCode)
        {
            throw new ReceiverCallException((int)response.StatusCode, $"The OData service's $metadata answered {(int)response.StatusCode}", text);
        }

        var model = EdmModel.Parse(text);
        Models[settings.ServiceAddress] = model;
        return model;
    }

    // ── XML payload → OData JSON, typed by $metadata ──────────────────────────
    private static string EntityJson(string xml, Target target, EdmModel model)
    {
        XElement root;
        using (var reader = XmlReader.Create(new StringReader(xml), SafeReading))
        {
            root = XDocument.Load(reader).Root ?? throw new InvalidOperationException("The OData payload is empty");
        }

        // <EntitySet><EntityType>…</EntityType></EntitySet>: the entity is the wrapper's first element child
        var first = root.Elements().FirstOrDefault();
        var entity = first is not null && first.HasElements ? first : root;
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            WriteStructured(writer, entity, target.Type is null ? null : model.Type(target.Type), model);
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static void WriteStructured(Utf8JsonWriter writer, XElement element, EdmStructured? type, EdmModel model)
    {
        writer.WriteStartObject();
        foreach (var child in element.Elements())
        {
            var name = child.Name.LocalName;
            writer.WritePropertyName(name);
            WriteValue(writer, child, type?.PropertyType(name, model) ?? type?.NavigationType(name, model), model);
        }

        writer.WriteEndObject();
    }

    private static void WriteValue(Utf8JsonWriter writer, XElement element, string? edmType, EdmModel model)
    {
        if ((string?)element.Attribute(XName.Get("nil", Xsi)) == "true")
        {
            writer.WriteNullValue();
            return;
        }

        var collection = edmType is not null && edmType.StartsWith("Collection(", StringComparison.Ordinal);
        var itemType = collection ? edmType![11..^1] : edmType;
        var structured = itemType is null ? null : model.Type(itemType);
        if (collection)
        {
            writer.WriteStartArray();
            foreach (var item in element.Elements())
            {
                WriteValue(writer, item, itemType, model);
            }

            writer.WriteEndArray();
            return;
        }

        if (structured is not null || (itemType is null && element.HasElements))
        {
            WriteStructured(writer, element, structured, model);
            return;
        }

        WritePrimitive(writer, element.Value, itemType);
    }

    private static void WritePrimitive(Utf8JsonWriter writer, string text, string? edmType)
    {
        switch (edmType)
        {
            case "Edm.Boolean":
                writer.WriteBooleanValue(text.Trim() is "true" or "1" || text.Trim().Equals("true", StringComparison.OrdinalIgnoreCase));
                return;
            case "Edm.Byte":
            case "Edm.SByte":
            case "Edm.Int16":
            case "Edm.Int32":
            case "Edm.Int64":
                writer.WriteRawValue(long.Parse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
                return;
            case "Edm.Decimal":
            case "Edm.Double":
            case "Edm.Single":
                writer.WriteRawValue(decimal.Parse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
                return;
            default:
                writer.WriteStringValue(text);
                return;
        }
    }

    // ── OData JSON answer → XML in the payload's shape ─────────────────────────
    private static string ResponseXml(string json, Target target)
    {
        using var document = JsonDocument.Parse(json);
        var setName = XmlConvert.EncodeLocalName(target.Set);
        var typeName = XmlConvert.EncodeLocalName(target.Type is null ? target.Set : target.Type[(target.Type.LastIndexOf('.') + 1)..]);
        var root = new XElement(setName, new XAttribute(XNamespace.Xmlns + "xsi", Xsi));
        if (document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("value", out var value) && value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
            {
                root.Add(ToElement(typeName, item));
            }
        }
        else
        {
            root.Add(ToElement(typeName, document.RootElement));
        }

        return root.ToString(SaveOptions.DisableFormatting);
    }

    private static XElement ToElement(string name, JsonElement value)
    {
        var element = new XElement(name);
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var member in value.EnumerateObject())
                {
                    if (member.Name.StartsWith('@') || member.Name.Contains("@odata.", StringComparison.Ordinal)) continue;
                    var childName = XmlConvert.EncodeLocalName(member.Name);
                    if (member.Value.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in member.Value.EnumerateArray()) element.Add(ToElement(childName, item));
                    }
                    else
                    {
                        element.Add(ToElement(childName, member.Value));
                    }
                }

                break;
            case JsonValueKind.Null:
                element.Add(new XAttribute(XName.Get("nil", Xsi), "true"));
                break;
            case JsonValueKind.String:
                element.Value = value.GetString() ?? string.Empty;
                break;
            default:
                element.Value = value.GetRawText();
                break;
        }

        return element;
    }

    // ── $metadata ─────────────────────────────────────────────────────────────
    private sealed record Target(string Set, string? Type);

    private sealed class EdmStructured
    {
        public Dictionary<string, string> Properties { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, string> Navigation { get; } = new(StringComparer.Ordinal);
        public string? BaseType { get; set; }

        public string? PropertyType(string name, EdmModel model) =>
            Properties.TryGetValue(name, out var t) ? t : BaseType is null ? null : model.Type(BaseType)?.PropertyType(name, model);

        public string? NavigationType(string name, EdmModel model) =>
            Navigation.TryGetValue(name, out var t) ? t : BaseType is null ? null : model.Type(BaseType)?.NavigationType(name, model);
    }

    private sealed class EdmModel
    {
        private readonly Dictionary<string, EdmStructured> types = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> sets = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> aliases = new(StringComparer.Ordinal);

        public EdmStructured? Type(string name)
        {
            var qualified = Qualify(name);
            return types.TryGetValue(qualified, out var type) ? type : null;
        }

        private string Qualify(string name)
        {
            var dot = name.LastIndexOf('.');
            if (dot <= 0) return name;
            var ns = name[..dot];
            return aliases.TryGetValue(ns, out var full) ? $"{full}.{name[(dot + 1)..]}" : name;
        }

        // "Orders(1)/Items" → the entity set Orders, then the navigation property Items
        public Target Resolve(string resourcePath)
        {
            var segments = resourcePath.Split('?')[0].Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length == 0) return new Target(resourcePath, null);
            var setName = KeyPredicate().Replace(segments[0], string.Empty);
            sets.TryGetValue(setName, out var type);
            var name = setName;
            foreach (var segment in segments.Skip(1))
            {
                var nav = KeyPredicate().Replace(segment, string.Empty);
                var current = type is null ? null : Type(type);
                var navType = current?.NavigationType(nav, this);
                if (navType is null) return new Target(nav, null);
                type = navType.StartsWith("Collection(", StringComparison.Ordinal) ? navType[11..^1] : navType;
                name = nav;
            }

            return new Target(name, type is null ? null : Qualify(type));
        }

        public static EdmModel Parse(string metadata)
        {
            var model = new EdmModel();
            XDocument document;
            using (var reader = XmlReader.Create(new StringReader(metadata), SafeReading))
            {
                document = XDocument.Load(reader);
            }

            foreach (var schema in document.Descendants(XName.Get("Schema", Edm)))
            {
                var ns = (string?)schema.Attribute("Namespace") ?? string.Empty;
                var alias = (string?)schema.Attribute("Alias");
                if (!string.IsNullOrEmpty(alias)) model.aliases[alias] = ns;
                foreach (var t in schema.Elements().Where(e => e.Name == XName.Get("EntityType", Edm) || e.Name == XName.Get("ComplexType", Edm)))
                {
                    var structured = new EdmStructured { BaseType = (string?)t.Attribute("BaseType") };
                    foreach (var p in t.Elements(XName.Get("Property", Edm))) structured.Properties[(string)p.Attribute("Name")!] = (string)p.Attribute("Type")!;
                    foreach (var p in t.Elements(XName.Get("NavigationProperty", Edm))) structured.Navigation[(string)p.Attribute("Name")!] = (string)p.Attribute("Type")!;
                    model.types[$"{ns}.{(string)t.Attribute("Name")!}"] = structured;
                }

                foreach (var set in schema.Descendants(XName.Get("EntitySet", Edm)))
                {
                    model.sets[(string)set.Attribute("Name")!] = (string)set.Attribute("EntityType")!;
                }
            }

            return model;
        }

        private static readonly Regex KeyPredicateRegex = new(@"\(.*\)$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

        private static Regex KeyPredicate() => KeyPredicateRegex;
    }
}
