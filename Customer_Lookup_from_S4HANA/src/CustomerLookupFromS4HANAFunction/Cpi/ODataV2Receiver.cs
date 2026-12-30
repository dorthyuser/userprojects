using System.Collections.Concurrent;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;

namespace CustomerLookupFromS4HANAFunction;

/// <summary>
/// The settings of one OData V2 receiver adapter, as the integration flow exports them (parameters and expressions filled
/// in). Operation: the adapter's own value ("Query(GET)", "Read(GET)", "Create(POST)", "Update(PUT)", "Merge",
/// "Patch(PATCH)", "Delete", "FunctionImport"). ContentType: "application/atom+xml" (the adapter's default) or
/// "application/json" — the format on the wire; inside the flow the payload is XML either way. Added by the build.
/// </summary>
public sealed record ODataV2ReceiverSettings(
    string ServiceAddress,
    string Operation,
    string ResourcePath,
    string? Query = null,
    string ContentType = "application/atom+xml",
    string Authentication = "None",
    string? User = null,
    string? Password = null,
    OAuth2ClientCredential? OAuth2 = null,
    bool CsrfProtected = true,
    int TimeoutMinutes = 1,
    string RequestHeaders = "",
    string ResponseHeaders = "");

/// <summary>
/// CPI's OData V2 receiver adapter, as SAP documents it ("Configure the OData V2 Receiver Adapter"):
///   - the payload in the flow is XML (&lt;EntitySet&gt;&lt;EntityType&gt;fields&lt;/EntityType&gt;&lt;/EntitySet&gt;),
///     sent to the service as Atom (the default) or JSON, the answer converted back to the same XML; a null is
///     xsi:nil="true" both ways;
///   - before the call the adapter reads $metadata (it types the JSON and finds a function import's HTTP method);
///   - Query / Read: GET with the query options; without a page size the service's own paging is followed (__next /
///     the Atom "next" link) and every page's entries are in the answer; Create: POST; Update: PUT; Merge: MERGE;
///     Patch: PATCH; Delete: DELETE; Function Import: the function's HTTP method from $metadata;
///   - CSRF protection (the default) fetches a token with a GET on the service root first;
///   - the status is the CamelHttpResponseCode header; message headers named in Request Headers ("*": all) are sent,
///     response headers named in Response Headers become message headers; an error status fails the call.
/// JSON on the wire follows OData V2's JSON format: Edm.Int64 and Edm.Decimal as strings, Edm.DateTime as
/// "/Date(ms)/". Not documented by SAP, so chosen here and listed as points to confirm with recorded messages: a JSON
/// answer's /Date(ms)/ becomes yyyy-MM-ddTHH:mm:ss (Atom's form); a function import's answer is wrapped in an element
/// named after the function. $batch and "Process in Pages" are refused by the analysis. Added by the build.
/// </summary>
public sealed class ODataV2Receiver(HttpClient http, OAuth2TokenClient tokens, ILogger<ODataV2Receiver> logger)
{
    private const string Atom = "http://www.w3.org/2005/Atom";
    private const string M = "http://schemas.microsoft.com/ado/2007/08/dataservices/metadata";
    private const string D = "http://schemas.microsoft.com/ado/2007/08/dataservices";
    private const string Xsi = "http://www.w3.org/2001/XMLSchema-instance";
    private const int MaxPages = 10_000;
    private static readonly ConcurrentDictionary<string, Edm> Models = new(StringComparer.Ordinal);
    private static readonly XmlReaderSettings SafeReading = new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };

    private static readonly HashSet<string> NotSent = new(StringComparer.OrdinalIgnoreCase)
    {
        "Host", "Content-Length", "Content-Type", "Accept", "Authorization", "Cookie", "Connection", "Transfer-Encoding",
        "Expect", "Upgrade", "Proxy-Authorization", "TE", "Trailer", "Keep-Alive", "X-CSRF-Token", "DataServiceVersion", "MaxDataServiceVersion"
    };

    public async Task CallAsync(ODataV2ReceiverSettings settings, CpiExchange exchange, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(Math.Max(1, settings.TimeoutMinutes)));
        var token = timeout.Token;
        var model = await ModelAsync(settings, token);
        var json = settings.ContentType.Contains("json", StringComparison.OrdinalIgnoreCase);
        var op = settings.Operation.ToLowerInvariant().Replace(" ", string.Empty);
        var resource = settings.ResourcePath.Trim().TrimStart('/');

        if (op.StartsWith("functionimport", StringComparison.Ordinal))
        {
            var name = resource.Split('(')[0];
            var function = model.Function(name) ?? throw new InvalidOperationException($"The OData V2 service's $metadata has no function import \"{name}\"");
            var method = new HttpMethod(function.HttpMethod.ToUpperInvariant());
            var (status, body, headers) = await SendAsync(settings, method, Url(settings, resource, settings.Query, json), null, exchange, token);
            Finish(settings, exchange, status, headers, body.Length == 0 ? string.Empty : ToXml(body, json, name, function.ReturnTypeName));
            return;
        }

        // The entries are named by the entity set's type in $metadata: a set it does not have is an error, not a guess
        var target = model.Resolve(resource);

        if (op.Contains("get") || op.StartsWith("query", StringComparison.Ordinal) || op.StartsWith("read", StringComparison.Ordinal))
        {
            var url = Url(settings, resource, settings.Query, json);
            var all = new List<XElement>();
            int status = 200;
            HttpResponseHeaders? last = null;
            for (var page = 0; url is not null && page < MaxPages; page++)
            {
                var (s, body, headers) = await SendAsync(settings, HttpMethod.Get, url, null, exchange, token);
                status = s;
                last = headers;
                var (entries, next) = Entries(body, json, target.TypeName);
                all.AddRange(entries);
                url = next is null ? null : Absolute(settings.ServiceAddress, next);
            }

            var root = new XElement(XmlConvert.EncodeLocalName(target.Set), new XAttribute(XNamespace.Xmlns + "xsi", Xsi), all);
            Finish(settings, exchange, status, last, root.ToString(SaveOptions.DisableFormatting));
            return;
        }

        var verb = op.Contains("patch") ? new HttpMethod("PATCH")
            : op.StartsWith("merge", StringComparison.Ordinal) ? new HttpMethod("MERGE")
            : op.Contains("put") || op.StartsWith("update", StringComparison.Ordinal) ? HttpMethod.Put
            : op.Contains("post") || op.StartsWith("create", StringComparison.Ordinal) ? HttpMethod.Post
            : op.Contains("delete") ? HttpMethod.Delete
            : throw new NotSupportedException($"The OData V2 operation \"{settings.Operation}\" is not supported by this client");
        HttpContent? content = null;
        if (verb != HttpMethod.Delete)
        {
            var entity = EntityOf(exchange.Body);
            content = json
                ? new StringContent(EntityJson(entity, model.Type(target.TypeName), model), Encoding.UTF8)
                : new StringContent(EntityAtom(entity, model.Type(target.TypeName), model), Encoding.UTF8);
            content.Headers.ContentType = MediaTypeHeaderValue.Parse(json ? "application/json" : "application/atom+xml");
        }

        var (code, answer, answerHeaders) = await SendAsync(settings, verb, Url(settings, resource, null, json), content, exchange, token);
        var xml = answer.Length == 0 ? string.Empty : new XElement(XmlConvert.EncodeLocalName(target.Set), new XAttribute(XNamespace.Xmlns + "xsi", Xsi), Entries(answer, json, target.TypeName).Entries).ToString(SaveOptions.DisableFormatting);
        Finish(settings, exchange, code, answerHeaders, xml);
    }

    private void Finish(ODataV2ReceiverSettings settings, CpiExchange exchange, int status, HttpResponseHeaders? headers, string body)
    {
        if (headers is not null)
        {
            foreach (var header in headers)
            {
                if (Listed(header.Key, settings.ResponseHeaders) && !NotSent.Contains(header.Key))
                {
                    exchange.Headers[header.Key] = string.Join(",", header.Value);
                }
            }
        }

        exchange.Headers["CamelHttpResponseCode"] = status.ToString(CultureInfo.InvariantCulture);
        exchange.Body = body;
    }

    private async Task<(int Status, string Body, HttpResponseHeaders Headers)> SendAsync(ODataV2ReceiverSettings settings, HttpMethod method, string url, HttpContent? content, CpiExchange exchange, CancellationToken token)
    {
        using var request = new HttpRequestMessage(method, url) { Content = content };
        await AuthorizeAsync(request, settings, token);
        request.Headers.Accept.ParseAdd(settings.ContentType.Contains("json", StringComparison.OrdinalIgnoreCase) ? "application/json" : "application/atom+xml,application/xml");
        request.Headers.TryAddWithoutValidation("DataServiceVersion", "2.0");
        request.Headers.TryAddWithoutValidation("MaxDataServiceVersion", "2.0");
        foreach (var (name, value) in exchange.Headers)
        {
            if (value is not null && Listed(name, settings.RequestHeaders) && !NotSent.Contains(name)
                && !name.StartsWith("Camel", StringComparison.OrdinalIgnoreCase) && !name.StartsWith("SAP", StringComparison.OrdinalIgnoreCase))
            {
                request.Headers.TryAddWithoutValidation(name, value);
            }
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
            logger.LogWarning("The OData V2 service answered {Status} for {Method}", status, method.Method);
            throw new ReceiverCallException(status, $"The OData V2 service answered {status}", body);
        }

        return (status, body, response.Headers);
    }

    private static string Url(ODataV2ReceiverSettings settings, string resource, string? query, bool json)
    {
        var url = $"{settings.ServiceAddress.TrimEnd('/')}/{resource}";
        return string.IsNullOrEmpty(query) ? url : $"{url}?{query.TrimStart('?')}";
    }

    private static string Absolute(string service, string next) =>
        Uri.TryCreate(next, UriKind.Absolute, out _) ? next : $"{service.TrimEnd('/')}/{next.TrimStart('/')}";

    // Header lists: names separated by | (SAP's docs) or by , (as SAP's own flows write them, e.g. the Amazon and IBP
    // packages — accepted 22 Dec 2026); a header name never holds either
    private static readonly char[] ListSeparators = ['|', ','];

    private static bool Listed(string name, string list)
    {
        if (string.IsNullOrWhiteSpace(list)) return false;
        var entries = list.Split(ListSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return entries.Contains("*") || entries.Any(e => e.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    private async Task AuthorizeAsync(HttpRequestMessage request, ODataV2ReceiverSettings settings, CancellationToken token)
    {
        switch (settings.Authentication.Replace(" ", string.Empty).ToLowerInvariant())
        {
            case "none":
            case "":
                return;
            case "basic":
                request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{settings.User}:{settings.Password}")));
                return;
            case "oauth2clientcredentials":
                var credential = settings.OAuth2 ?? throw new InvalidOperationException("OAuth2 client credentials are not set for the OData V2 receiver");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await tokens.TokenAsync(credential, token));
                return;
            default:
                throw new NotSupportedException($"The OData V2 receiver's authentication \"{settings.Authentication}\" is not supported by this client");
        }
    }

    private async Task<string> CsrfTokenAsync(ODataV2ReceiverSettings settings, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, settings.ServiceAddress.TrimEnd('/') + "/");
        await AuthorizeAsync(request, settings, token);
        request.Headers.TryAddWithoutValidation("X-CSRF-Token", "Fetch");
        using var response = await http.SendAsync(request, token);
        return response.Headers.TryGetValues("X-CSRF-Token", out var values) ? values.First() : throw new ReceiverCallException((int)response.StatusCode, "The OData V2 service gave no CSRF token", string.Empty);
    }

    private async Task<Edm> ModelAsync(ODataV2ReceiverSettings settings, CancellationToken token)
    {
        if (Models.TryGetValue(settings.ServiceAddress, out var cached)) return cached;
        using var request = new HttpRequestMessage(HttpMethod.Get, settings.ServiceAddress.TrimEnd('/') + "/$metadata");
        await AuthorizeAsync(request, settings, token);
        using var response = await http.SendAsync(request, token);
        var text = await response.Content.ReadAsStringAsync(token);
        if (!response.IsSuccessStatusCode) throw new ReceiverCallException((int)response.StatusCode, $"The OData V2 service's $metadata answered {(int)response.StatusCode}", text);
        var model = Edm.Parse(text);
        Models[settings.ServiceAddress] = model;
        return model;
    }

    // ── XML payload → the wire ────────────────────────────────────────────────
    private static XElement EntityOf(string xml)
    {
        using var reader = XmlReader.Create(new StringReader(xml), SafeReading);
        var root = XDocument.Load(reader).Root ?? throw new InvalidOperationException("The OData payload is empty");
        var first = root.Elements().FirstOrDefault();
        return first is not null && first.HasElements ? first : root;
    }

    private static bool IsNil(XElement e) => (string?)e.Attribute(XName.Get("nil", Xsi)) == "true";

    private static string EntityAtom(XElement entity, Edm.Structured? type, Edm model) =>
        "<?xml version=\"1.0\" encoding=\"utf-8\"?>" + AtomEntry(entity, type, model).ToString(SaveOptions.DisableFormatting);

    private static XElement AtomEntry(XElement entity, Edm.Structured? type, Edm model)
    {
        var properties = new XElement(XName.Get("properties", M));
        var entry = new XElement(XName.Get("entry", Atom), new XAttribute(XNamespace.Xmlns + "m", M), new XAttribute(XNamespace.Xmlns + "d", D));
        foreach (var child in entity.Elements())
        {
            var name = child.Name.LocalName;
            var nav = type?.Navigation(name, model);
            if (nav is not null && child.HasElements)
            {
                var targetType = model.Type(nav.Type);
                var items = child.Elements().First().HasElements ? child.Elements().ToList() : new List<XElement> { child };
                var inline = nav.Many
                    ? new XElement(XName.Get("feed", Atom), items.Select(i => AtomEntry(i, targetType, model)))
                    : (object)AtomEntry(items[0], targetType, model);
                entry.Add(new XElement(XName.Get("link", Atom),
                    new XAttribute("rel", $"http://schemas.microsoft.com/ado/2007/08/dataservices/related/{name}"),
                    new XAttribute("type", $"application/atom+xml;type={(nav.Many ? "feed" : "entry")}"),
                    new XAttribute("title", name),
                    new XElement(XName.Get("inline", M), inline)));
                continue;
            }

            var property = new XElement(XName.Get(name, D));
            if (IsNil(child)) property.Add(new XAttribute(XName.Get("null", M), "true"));
            else if (child.HasElements) property.Add(child.Elements().Select(e => new XElement(XName.Get(e.Name.LocalName, D), e.Value)));
            else property.Value = child.Value;
            properties.Add(property);
        }

        entry.Add(new XElement(XName.Get("content", Atom), new XAttribute("type", "application/xml"), properties));
        return entry;
    }

    private static string EntityJson(XElement entity, Edm.Structured? type, Edm model)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer)) WriteJsonEntity(writer, entity, type, model);
        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static void WriteJsonEntity(Utf8JsonWriter writer, XElement entity, Edm.Structured? type, Edm model)
    {
        writer.WriteStartObject();
        foreach (var child in entity.Elements())
        {
            var name = child.Name.LocalName;
            writer.WritePropertyName(name);
            var nav = type?.Navigation(name, model);
            if (nav is not null && child.HasElements)
            {
                var targetType = model.Type(nav.Type);
                var items = child.Elements().First().HasElements ? child.Elements().ToList() : new List<XElement> { child };
                if (nav.Many)
                {
                    writer.WriteStartArray();
                    foreach (var item in items) WriteJsonEntity(writer, item, targetType, model);
                    writer.WriteEndArray();
                }
                else
                {
                    WriteJsonEntity(writer, items[0], targetType, model);
                }

                continue;
            }

            if (IsNil(child)) { writer.WriteNullValue(); continue; }
            var edmType = type?.Property(name, model);
            var complex = edmType is null ? null : model.Type(edmType);
            if (complex is not null || child.HasElements) { WriteJsonEntity(writer, child, complex, model); continue; }
            WriteJsonValue(writer, child.Value, edmType);
        }

        writer.WriteEndObject();
    }

    // OData V2 JSON: Int64 and Decimal as strings, DateTime as /Date(ms)/, DateTimeOffset as /Date(ms+0000)/
    private static void WriteJsonValue(Utf8JsonWriter writer, string text, string? edmType)
    {
        switch (edmType)
        {
            case "Edm.Boolean":
                writer.WriteBooleanValue(text.Trim() is "1" || text.Trim().Equals("true", StringComparison.OrdinalIgnoreCase));
                return;
            case "Edm.Byte":
            case "Edm.SByte":
            case "Edm.Int16":
            case "Edm.Int32":
                writer.WriteRawValue(long.Parse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
                return;
            case "Edm.Double":
            case "Edm.Single":
                writer.WriteRawValue(double.Parse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture).ToString("R", CultureInfo.InvariantCulture));
                return;
            case "Edm.DateTime":
                writer.WriteStringValue(text.StartsWith("/Date(", StringComparison.Ordinal) ? text : $"/Date({DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).ToUnixTimeMilliseconds()})/");
                return;
            case "Edm.DateTimeOffset":
                writer.WriteStringValue(text.StartsWith("/Date(", StringComparison.Ordinal) ? text : $"/Date({DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).ToUnixTimeMilliseconds()}+0000)/");
                return;
            default:
                writer.WriteStringValue(text); // Edm.String, Int64, Decimal, Guid, Time, Binary
                return;
        }
    }

    // ── The wire → XML ────────────────────────────────────────────────────────
    private static (List<XElement> Entries, string? Next) Entries(string body, bool json, string entityTypeName)
    {
        var name = XmlConvert.EncodeLocalName(entityTypeName);
        if (body.Length == 0) return (new List<XElement>(), null);
        if (json)
        {
            using var document = JsonDocument.Parse(body);
            var d = document.RootElement.TryGetProperty("d", out var inner) ? inner : document.RootElement;
            if (d.ValueKind == JsonValueKind.Object && d.TryGetProperty("results", out var results) && results.ValueKind == JsonValueKind.Array)
            {
                var next = d.TryGetProperty("__next", out var n) ? n.GetString() : null;
                return (results.EnumerateArray().Select(r => JsonElementToXml(TypeNameOf(r) ?? name, r)).ToList(), next);
            }

            if (d.ValueKind == JsonValueKind.Array) return (d.EnumerateArray().Select(r => JsonElementToXml(TypeNameOf(r) ?? name, r)).ToList(), null);
            return (new List<XElement> { JsonElementToXml(TypeNameOf(d) ?? name, d) }, null);
        }

        XDocument atom;
        using (var reader = XmlReader.Create(new StringReader(body), SafeReading)) atom = XDocument.Load(reader);
        var root = atom.Root!;
        var entries = root.Name == XName.Get("entry", Atom) ? new List<XElement> { root } : root.Elements(XName.Get("entry", Atom)).ToList();
        var nextLink = root.Elements(XName.Get("link", Atom)).FirstOrDefault(l => (string?)l.Attribute("rel") == "next");
        return (entries.Select(e => AtomEntryToXml(name, e)).ToList(), (string?)nextLink?.Attribute("href"));
    }

    private static XElement AtomEntryToXml(string name, XElement entry)
    {
        var element = new XElement(name);
        var properties = entry.Element(XName.Get("content", Atom))?.Element(XName.Get("properties", M)) ?? entry.Element(XName.Get("properties", M));
        foreach (var p in properties?.Elements() ?? Enumerable.Empty<XElement>())
        {
            element.Add(AtomPropertyToXml(p));
        }

        foreach (var link in entry.Elements(XName.Get("link", Atom)))
        {
            var inline = link.Element(XName.Get("inline", M));
            if (inline is null || !inline.HasElements) continue;
            var nav = new XElement(XmlConvert.EncodeLocalName((string?)link.Attribute("title") ?? "Navigation"));
            var inner = inline.Elements().First();
            var innerEntries = inner.Name == XName.Get("entry", Atom) ? new List<XElement> { inner } : inner.Elements(XName.Get("entry", Atom)).ToList();
            foreach (var e in innerEntries) nav.Add(AtomEntryToXml(XmlConvert.EncodeLocalName(EntityNameOf(e)), e));
            element.Add(nav);
        }

        return element;
    }

    private static string EntityNameOf(XElement entry)
    {
        var term = (string?)entry.Elements(XName.Get("category", Atom)).FirstOrDefault()?.Attribute("term") ?? "Entry";
        return term[(term.LastIndexOf('.') + 1)..];
    }

    private static XElement AtomPropertyToXml(XElement p)
    {
        var e = new XElement(XmlConvert.EncodeLocalName(p.Name.LocalName));
        if ((string?)p.Attribute(XName.Get("null", M)) == "true") e.Add(new XAttribute(XName.Get("nil", Xsi), "true"));
        else if (p.HasElements) e.Add(p.Elements().Select(AtomPropertyToXml));
        else e.Value = p.Value;
        return e;
    }

    private static XElement JsonElementToXml(string name, JsonElement value)
    {
        var element = new XElement(name);
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var member in value.EnumerateObject())
                {
                    if (member.Name.StartsWith("__", StringComparison.Ordinal)) continue;
                    if (member.Value.ValueKind == JsonValueKind.Object && member.Value.TryGetProperty("__deferred", out _)) continue;
                    var child = XmlConvert.EncodeLocalName(member.Name);
                    if (member.Value.ValueKind == JsonValueKind.Object && member.Value.TryGetProperty("results", out var results) && results.ValueKind == JsonValueKind.Array)
                    {
                        // An expanded navigation: its entries are named by their entity type, as with Atom
                        element.Add(new XElement(child, results.EnumerateArray().Select(r => JsonElementToXml(TypeNameOf(r) ?? child, r))));
                    }
                    else if (member.Value.ValueKind == JsonValueKind.Object && TypeNameOf(member.Value) is { } single)
                    {
                        element.Add(new XElement(child, JsonElementToXml(single, member.Value)));
                    }
                    else
                    {
                        element.Add(JsonElementToXml(child, member.Value));
                    }
                }

                break;
            case JsonValueKind.Null:
                element.Add(new XAttribute(XName.Get("nil", Xsi), "true"));
                break;
            case JsonValueKind.String:
                var text = value.GetString() ?? string.Empty;
                var date = Regex.Match(text, @"^/Date\((-?\d+)([+-]\d{4})?\)/$", RegexOptions.None, TimeSpan.FromSeconds(1));
                element.Value = date.Success
                    ? DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(date.Groups[1].Value, CultureInfo.InvariantCulture)).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)
                    : text;
                break;
            default:
                element.Value = value.GetRawText();
                break;
        }

        return element;
    }

    // An entry's entity type from its __metadata (e.g. "API.A_CustomerReturnTextType" → "A_CustomerReturnTextType")
    private static string? TypeNameOf(JsonElement entry) =>
        entry.ValueKind == JsonValueKind.Object && entry.TryGetProperty("__metadata", out var m) && m.TryGetProperty("type", out var t) && t.GetString() is { } type
            ? XmlConvert.EncodeLocalName(type[(type.LastIndexOf('.') + 1)..])
            : null;

    private static string ToXml(string body, bool json, string function, string returnType)
    {
        var (entries, _) = Entries(body, json, returnType);
        return new XElement(XmlConvert.EncodeLocalName(function), new XAttribute(XNamespace.Xmlns + "xsi", Xsi), entries).ToString(SaveOptions.DisableFormatting);
    }

    // ── $metadata (EDMX 1.0; schema namespaces differ by version: read by local name) ─────
    private sealed class Edm
    {
        public sealed record Nav(string Type, bool Many);
        public sealed record FunctionImport(string HttpMethod, string ReturnTypeName);

        public sealed class Structured
        {
            public Dictionary<string, string> Properties { get; } = new(StringComparer.Ordinal);
            public Dictionary<string, Nav> Navigations { get; } = new(StringComparer.Ordinal);
            public string? BaseType { get; set; }
            public string? Property(string name, Edm model) => Properties.TryGetValue(name, out var t) ? t : BaseType is null ? null : model.Type(BaseType)?.Property(name, model);
            public Nav? Navigation(string name, Edm model) => Navigations.TryGetValue(name, out var n) ? n : BaseType is null ? null : model.Type(BaseType)?.Navigation(name, model);
        }

        private readonly Dictionary<string, Structured> types = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> sets = new(StringComparer.Ordinal);
        private readonly Dictionary<string, FunctionImport> functions = new(StringComparer.Ordinal);

        public Structured? Type(string? name) => name is not null && types.TryGetValue(name, out var t) ? t : name is not null && types.TryGetValue(name[(name.LastIndexOf('.') + 1)..], out t) ? t : null;
        public FunctionImport? Function(string name) => functions.TryGetValue(name, out var f) ? f : null;

        public (string Set, string TypeName) Resolve(string resource)
        {
            var set = Regex.Replace(resource.Split('?')[0].Split('/')[0], @"\(.*\)$", string.Empty, RegexOptions.None, TimeSpan.FromSeconds(1));
            var type = sets.TryGetValue(set, out var t) ? t : throw new InvalidOperationException($"The OData V2 service's $metadata has no entity set \"{set}\"");
            return (set, type[(type.LastIndexOf('.') + 1)..]);
        }

        public static Edm Parse(string metadata)
        {
            var model = new Edm();
            XDocument document;
            using (var reader = XmlReader.Create(new StringReader(metadata), SafeReading)) document = XDocument.Load(reader);
            var associations = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            foreach (var schema in document.Descendants().Where(e => e.Name.LocalName == "Schema"))
            {
                var ns = (string?)schema.Attribute("Namespace") ?? string.Empty;
                foreach (var a in schema.Elements().Where(e => e.Name.LocalName == "Association"))
                {
                    associations[$"{ns}.{(string?)a.Attribute("Name")}"] = a.Elements().Where(e => e.Name.LocalName == "End")
                        .ToDictionary(e => (string?)e.Attribute("Role") ?? string.Empty, e => $"{(string?)e.Attribute("Type")}|{(string?)e.Attribute("Multiplicity")}");
                }
            }

            foreach (var schema in document.Descendants().Where(e => e.Name.LocalName == "Schema"))
            {
                var ns = (string?)schema.Attribute("Namespace") ?? string.Empty;
                foreach (var t in schema.Elements().Where(e => e.Name.LocalName is "EntityType" or "ComplexType"))
                {
                    var s = new Structured { BaseType = (string?)t.Attribute("BaseType") };
                    foreach (var p in t.Elements().Where(e => e.Name.LocalName == "Property")) s.Properties[(string)p.Attribute("Name")!] = (string)p.Attribute("Type")!;
                    foreach (var n in t.Elements().Where(e => e.Name.LocalName == "NavigationProperty"))
                    {
                        var rel = (string?)n.Attribute("Relationship") ?? string.Empty;
                        if (associations.TryGetValue(rel, out var ends) && ends.TryGetValue((string?)n.Attribute("ToRole") ?? string.Empty, out var end))
                        {
                            var parts = end.Split('|');
                            s.Navigations[(string)n.Attribute("Name")!] = new Nav(parts[0], parts[1] == "*");
                        }
                    }

                    model.types[$"{ns}.{(string)t.Attribute("Name")!}"] = s;
                    model.types[(string)t.Attribute("Name")!] = s;
                }

                foreach (var container in schema.Elements().Where(e => e.Name.LocalName == "EntityContainer"))
                {
                    foreach (var set in container.Elements().Where(e => e.Name.LocalName == "EntitySet")) model.sets[(string)set.Attribute("Name")!] = (string)set.Attribute("EntityType")!;
                    foreach (var f in container.Elements().Where(e => e.Name.LocalName == "FunctionImport"))
                    {
                        var method = (string?)f.Attributes().FirstOrDefault(a => a.Name.LocalName == "HttpMethod") ?? "GET";
                        var ret = ((string?)f.Attribute("ReturnType") ?? "Result").Replace("Collection(", string.Empty).TrimEnd(')');
                        model.functions[(string)f.Attribute("Name")!] = new FunctionImport(method, ret[(ret.LastIndexOf('.') + 1)..]);
                    }
                }
            }

            return model;
        }
    }
}
