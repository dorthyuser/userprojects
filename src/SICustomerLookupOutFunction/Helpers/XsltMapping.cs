using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Xsl;

namespace SICustomerLookupOutFunction;

/// <summary>
/// Runs a PI/PO XSLT mapping exactly as it was exported. The stylesheet is the original file, embedded unchanged as
/// "Mappings/{file name}" (Directory.Build.targets), compiled once with .NET's XslCompiledTransform (XSLT 1.0).
/// Scripts are off, and neither the stylesheet nor the message may load a DTD. document('') reads the stylesheet itself
/// (a lookup table kept in it); no other document may be read. PI's value-mapping lookups
/// (com.sap.aii.mapping.value.api.XIVMService executeMapping) are answered from Mappings/value-mappings.json, the
/// value mappings of the export. Added by the build: never write or change it, and never change the files in Mappings/.
/// </summary>
public static class XsltMapping
{
    private const string ValueMappingNamespace = "com.sap.aii.mapping.value.api.XIVMService";
    private const string BaseUri = "ai2dev-mapping:///Mappings/";

    private static readonly ConcurrentDictionary<string, Lazy<Compiled>> Mappings = new(StringComparer.Ordinal);
    private static readonly Lazy<ValueMappingFunctions> ValueMappings = new(ValueMappingFunctions.Load);

    private static readonly XmlReaderSettings SafeReading = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null
    };

    /// <summary>
    /// The message after the mapping. mapping: the file name in Mappings/, e.g. "OrderToSalesOrder.xsl";
    /// parameters: the values of the stylesheet's top-level parameters (a parameterised mapping), if any.
    /// </summary>
    public static string Transform(string mapping, string message, IReadOnlyDictionary<string, string>? parameters = null)
    {
        var compiled = Mappings.GetOrAdd(mapping, name => new Lazy<Compiled>(() => Load(name))).Value;
        var arguments = new XsltArgumentList();
        foreach (var (name, value) in parameters ?? new Dictionary<string, string>())
        {
            arguments.AddParam(name, string.Empty, value);
        }

        arguments.AddExtensionObject(ValueMappingNamespace, ValueMappings.Value);
        arguments.AddExtensionObject("java:" + ValueMappingNamespace, ValueMappings.Value);

        // The stylesheet's own xsl:output (method, indent, declaration, encoding); UTF-8 without a byte order mark
        var output = compiled.Transform.OutputSettings!.Clone();
        if (output.Encoding is UTF8Encoding)
        {
            output.Encoding = new UTF8Encoding(false);
        }

        using var buffer = new MemoryStream();
        using (var input = XmlReader.Create(new StringReader(message), SafeReading))
        using (var writer = XmlWriter.Create(buffer, output))
        {
            compiled.Transform.Transform(input, arguments, writer, compiled.Resolver);
        }

        return output.Encoding.GetString(buffer.ToArray());
    }

    private static Compiled Load(string mapping)
    {
        var bytes = ReadResource($"Mappings/{mapping}") ?? throw new InvalidOperationException($"The mapping {mapping} is not in Mappings/");
        return Compile(mapping, bytes);
    }

    // One stylesheet compiled as the function compiles it (the build also runs this on the export's XSLT files, before
    // any code is written: a stylesheet .NET cannot compile is said then)
    private static Compiled Compile(string mapping, byte[] bytes)
    {
        var uri = new Uri(BaseUri + Uri.EscapeDataString(mapping));
        var xslt = new XslCompiledTransform();
        using (var reader = XmlReader.Create(new MemoryStream(bytes), SafeReading, uri.AbsoluteUri))
        {
            xslt.Load(reader, new XsltSettings(enableDocumentFunction: true, enableScript: false), null);
        }

        return new Compiled(xslt, new StylesheetOnlyResolver(uri, bytes));
    }

    private static byte[]? ReadResource(string name)
    {
        using var stream = typeof(XsltMapping).Assembly.GetManifestResourceStream(name);
        if (stream is null)
        {
            return null;
        }

        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private sealed record Compiled(XslCompiledTransform Transform, XmlResolver Resolver);

    /// <summary>document(''): the stylesheet itself; any other document is refused.</summary>
    private sealed class StylesheetOnlyResolver(Uri stylesheet, byte[] content) : XmlResolver
    {
        public override object GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
        {
            if (absoluteUri != stylesheet)
            {
                throw new XsltException($"The mapping may read only itself with document(''), not {absoluteUri}");
            }

            return new MemoryStream(content, writable: false);
        }
    }

    /// <summary>
    /// PI's value-mapping lookup from XSLT, as SAP's PI 7.5 Javadoc gives the five-argument XIVMService.executeMapping
    /// "for xslt": no exception — no value, an unknown identifier or a source value in more than one group answers no
    /// value (null in PI, which XSLT writes as nothing; an empty string here). PI's groups link the schemes both ways,
    /// so a table answers a lookup in either direction.
    /// </summary>
    private sealed class ValueMappingFunctions(IReadOnlyList<ValueMappingTable> tables)
    {
        public static ValueMappingFunctions Load()
        {
            var json = ReadResource("Mappings/value-mappings.json");
            var tables = json is null ? [] : JsonSerializer.Deserialize<List<ValueMappingTable>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
            return new ValueMappingFunctions(tables);
        }

        // Called by the stylesheet as ValueMap:executeMapping(sourceAgency, sourceScheme, sourceValue, targetAgency, targetScheme)
#pragma warning disable CA1822, IDE1006 // the XSLT calls this name on an instance
        public string executeMapping(string sourceAgency, string sourceScheme, string sourceValue, string targetAgency, string targetScheme)
#pragma warning restore CA1822, IDE1006
        {
            var found = new HashSet<string>(StringComparer.Ordinal);
            foreach (var table in tables)
            {
                var forward = table.SourceAgency == sourceAgency && table.SourceScheme == sourceScheme && table.TargetAgency == targetAgency && table.TargetScheme == targetScheme;
                var backward = table.TargetAgency == sourceAgency && table.TargetScheme == sourceScheme && table.SourceAgency == targetAgency && table.SourceScheme == targetScheme;
                foreach (var entry in table.Entries)
                {
                    if (forward && entry.Source == sourceValue)
                    {
                        found.Add(entry.Target);
                    }
                    else if (backward && entry.Target == sourceValue)
                    {
                        found.Add(entry.Source);
                    }
                }
            }

            return found.Count == 1 ? found.First() : string.Empty;
        }
    }

    private sealed record ValueMappingTable(string SourceAgency, string SourceScheme, string TargetAgency, string TargetScheme, List<ValueMappingEntry> Entries);

    private sealed record ValueMappingEntry(string Source, string Target);
}
