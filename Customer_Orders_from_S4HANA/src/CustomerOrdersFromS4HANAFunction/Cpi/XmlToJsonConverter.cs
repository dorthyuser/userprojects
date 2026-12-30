using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace CustomerOrdersFromS4HANAFunction;

/// <summary>
/// CPI's XML to JSON Converter step, as SAP documents it (Conversion Rules for XML to JSON Conversion, How Streaming in
/// the XML-to-JSON Converter Works, Limitations, Transformation to a JSON Message without Root Element Tag,
/// Transformations from XML format to JSON format with and without Namespace Mapping):
///   - an element is a member named [JSON prefix + separator +] local name; attributes are "@name" members first, then
///     the children, then the element's own text as "$"; an empty element is ""; every value is a JSON string;
///   - without streaming, children of the same name form one array (in the place of the first one — the order
///     between names is not kept, as SAP says);
///   - with streaming, every element ("all") or the listed paths ("specific ones") are arrays, built as the elements
///     come: same-name neighbours share one array, a repeat further on is a second member of the same name (SAP: an
///     invalid JSON document) and an element not listed but repeated gives duplicate members;
///   - Suppress JSON Root Element: the root's value alone ("v", "" or its object);
///   - Use Namespace Mapping: a mapped namespace gives its JSON prefix; an unmapped namespace written with an XML
///     prefix keeps that prefix; an unmapped default namespace fails ("Invalid JSON namespace") — with streaming it is
///     ignored. Without namespace mapping only local names are used.
/// Whitespace between elements is ignored; comments and processing instructions are dropped. The output is compact.
/// Added by the build: never write or change it.
/// </summary>
public static class XmlToJsonConverter
{
    private static readonly XmlReaderSettings SafeReading = new() { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
    private static readonly JsonWriterOptions Compact = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, Indented = false, SkipValidation = true };

    /// <param name="namespaceMapping">JSON prefix → XML namespace (CpiXPath.NamespaceMapping of the step's mapping), or null</param>
    /// <param name="arrayPaths">with streaming and "specific ones": the absolute element paths (/root/B or root/B) that are arrays</param>
    public static string Convert(
        string xml,
        bool suppressRootElement = false,
        bool streaming = false,
        bool allElementsAsArrays = false,
        IReadOnlyList<string>? arrayPaths = null,
        bool useNamespaces = false,
        IReadOnlyDictionary<string, string>? namespaceMapping = null,
        string? separator = ":")
    {
        XDocument document;
        using (var reader = XmlReader.Create(new StringReader(xml ?? string.Empty), SafeReading))
        {
            document = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }

        var root = document.Root ?? throw new InvalidOperationException("The XML to JSON Converter got no XML root element");
        var context = new Context(useNamespaces, namespaceMapping, string.IsNullOrEmpty(separator) ? ":" : separator!, streaming,
            allElementsAsArrays, (arrayPaths ?? []).Select(p => p.Trim().Trim('/')).Where(p => p.Length > 0).ToHashSet(StringComparer.Ordinal));

        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer, Compact))
        {
            var rootPath = context.PathName(root);
            if (suppressRootElement)
            {
                WriteValue(writer, root, rootPath, context);
            }
            else
            {
                writer.WriteStartObject();
                writer.WritePropertyName(context.Name(root));
                if (streaming && context.IsArray(rootPath))
                {
                    writer.WriteStartArray();
                    WriteValue(writer, root, rootPath, context);
                    writer.WriteEndArray();
                }
                else
                {
                    WriteValue(writer, root, rootPath, context);
                }

                writer.WriteEndObject();
            }
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    // The value of an element: a string, or an object of its attributes, children and text
    private static void WriteValue(Utf8JsonWriter writer, XElement element, string path, Context context)
    {
        var attributes = element.Attributes().Where(a => !a.IsNamespaceDeclaration).ToList();
        var children = element.Elements().ToList();
        var text = string.Concat(element.Nodes().OfType<XText>().Select(t => t.Value));
        if (attributes.Count == 0 && children.Count == 0)
        {
            writer.WriteStringValue(text);
            return;
        }

        writer.WriteStartObject();
        foreach (var attribute in attributes)
        {
            writer.WriteString("@" + context.Name(attribute), attribute.Value);
        }

        if (context.Streaming)
        {
            // In document order; neighbours of the same name that are arrays share one array
            for (var i = 0; i < children.Count;)
            {
                var child = children[i];
                var name = context.Name(child);
                var childPath = $"{path}/{context.PathName(child)}";
                writer.WritePropertyName(name);
                if (context.IsArray(childPath))
                {
                    writer.WriteStartArray();
                    var j = i;
                    while (j < children.Count && context.Name(children[j]) == name)
                    {
                        WriteValue(writer, children[j], childPath, context);
                        j++;
                    }

                    writer.WriteEndArray();
                    i = j;
                }
                else
                {
                    WriteValue(writer, child, childPath, context);
                    i++;
                }
            }
        }
        else
        {
            // One member per name, where the name first occurs; more than one element of that name → an array
            foreach (var group in children.GroupBy(c => context.Name(c)))
            {
                var items = group.ToList();
                writer.WritePropertyName(group.Key);
                if (items.Count > 1)
                {
                    writer.WriteStartArray();
                    foreach (var item in items)
                    {
                        WriteValue(writer, item, $"{path}/{context.PathName(item)}", context);
                    }

                    writer.WriteEndArray();
                }
                else
                {
                    WriteValue(writer, items[0], $"{path}/{context.PathName(items[0])}", context);
                }
            }
        }

        // The element's own text; whitespace between child elements is not a value
        if (children.Count == 0 ? text.Length > 0 : !string.IsNullOrWhiteSpace(text))
        {
            writer.WriteString("$", children.Count == 0 ? text : string.Concat(element.Nodes().OfType<XText>().Where(t => !string.IsNullOrWhiteSpace(t.Value)).Select(t => t.Value)));
        }

        writer.WriteEndObject();
    }

    private sealed class Context(bool useNamespaces, IReadOnlyDictionary<string, string>? mapping, string separator, bool streaming, bool allArrays, HashSet<string> arrayPaths)
    {
        private readonly Dictionary<string, string> prefixes = (mapping ?? new Dictionary<string, string>())
            .GroupBy(m => m.Value, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First().Key, StringComparer.Ordinal);

        public bool Streaming { get; } = streaming;

        public bool IsArray(string path) => Streaming && (allArrays || arrayPaths.Contains(path));

        // A path step: the element's local name (the paths in the step's table are written with names)
        public string PathName(XElement element) => element.Name.LocalName;

        public string Name(XElement element) => Qualified(element.Name, element.GetPrefixOfNamespace(element.Name.Namespace), isAttribute: false);

        public string Name(XAttribute attribute) =>
            Qualified(attribute.Name, attribute.Name.Namespace == XNamespace.None ? null : attribute.Parent?.GetPrefixOfNamespace(attribute.Name.Namespace), isAttribute: true);

        private string Qualified(XName name, string? xmlPrefix, bool isAttribute)
        {
            if (!useNamespaces || name.Namespace == XNamespace.None)
            {
                return name.LocalName;
            }

            if (prefixes.TryGetValue(name.NamespaceName, out var jsonPrefix))
            {
                return $"{jsonPrefix}{separator}{name.LocalName}";
            }

            if (!string.IsNullOrEmpty(xmlPrefix))
            {
                return $"{xmlPrefix}{separator}{name.LocalName}";
            }

            // An unmapped default namespace: an error without streaming, ignored with streaming (SAP's limitation)
            return Streaming || isAttribute ? name.LocalName : throw new InvalidOperationException($"Invalid JSON namespace: {name.NamespaceName}");
        }
    }
}
