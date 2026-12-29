using System.Collections.Concurrent;
using System.Xml;
using Saxon.Api;

namespace ReceiveIRTActualsDataFromIRTDuringAClinicalStudyFunction;

/// <summary>The XSLT Mapping step's Output Format: the result as bytes (Bytes) or as text (String).</summary>
public enum XsltOutput
{
    Bytes,
    String
}

/// <summary>
/// Runs a CPI XSLT mapping exactly as it was exported, with Saxon: the engine CPI itself runs XSLT with, here its free
/// .NET edition SaxonCS-HE (Saxonica, MPL 2.0). XSLT 1.0, 2.0 and 3.0. The stylesheet, and every stylesheet it includes
/// or imports, is the original file, embedded unchanged as "Mappings/{file name}" (Directory.Build.targets) and compiled
/// once. As in CPI:
/// - every stylesheet parameter is filled from the message header, or else the exchange property, of the same name
///   ("All parameters defined in the XSLT mapping are automatically bound": SAP, Access Header and Properties in XSLT
///   Mapping); the parameter "exchange" is the message itself, which cpi:setHeader / cpi:setProperty
///   (namespace http://sap.com/it/) take first, to set a header / exchange property to the string value of a value;
/// - the message is the source document and the global context item; the stylesheet's own xsl:output writes the result,
///   as bytes in its encoding (Output Format Bytes) or as text (Output Format String);
/// - current-dateTime() is the time now, in UTC.
/// Neither a stylesheet nor the message may hold a DTD; doc() / document() read only the embedded mapping files, and
/// unparsed-text(), json-doc() and collection() read nothing. Added by the build: never write or change it, and never
/// change the files in Mappings/.
/// </summary>
public static class XsltMapping
{
    private const string BaseUri = "ai2dev-mapping:///Mappings/";
    private const string CpiNamespace = "http://sap.com/it/";

    private static readonly XmlReaderSettings SafeReading = new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null
    };

    private static readonly Processor Engine = NewEngine();
    private static readonly ConcurrentDictionary<string, Lazy<XsltExecutable>> Mappings = new(StringComparer.Ordinal);

    /// <summary>
    /// The XSLT step: the exchange's body after the mapping. mapping: the file name in Mappings/, e.g. "Order.xsl";
    /// output: the step's Output Format.
    /// </summary>
    public static void Apply(string mapping, CpiExchange exchange, XsltOutput output)
    {
        ArgumentNullException.ThrowIfNull(exchange);
        var executable = Mappings.GetOrAdd(mapping, name => new Lazy<XsltExecutable>(() => Compile(name))).Value;
        var transformer = executable.Load30();
        transformer.XmlDocumentResolver = ReadMappingFile;
        transformer.TextResolver = ReadNothing;
        transformer.ResultDocumentHandler = (href, _) => throw new InvalidOperationException($"The mapping {mapping} writes a second result document ({href}): a CPI XSLT step has one result");
        // xsl:message goes to CPI's own server log; xsl:message terminate="yes" still ends the mapping with an error
        transformer.MessageListener = _ => { };
        var now = DateTimeOffset.UtcNow;
        transformer.GetUnderlyingController.setCurrentDateTime(
            global::Saxon.Hej.value.DateTimeValue.fromJavaInstant(now.ToUnixTimeSeconds(), (int)(now.UtcTicks % TimeSpan.TicksPerSecond * 100)));

        var parameters = new Dictionary<QName, XdmValue>();
        foreach (var name in executable.GetGlobalParameters().Keys)
        {
            if (name.Uri.Length != 0)
            {
                continue;
            }

            if (name.LocalName == "exchange")
            {
                parameters[name] = new XdmExternalObject(exchange);
            }
            else if (ParameterValue(exchange, name.LocalName) is { } value)
            {
                parameters[name] = value;
            }
        }

        transformer.SetStylesheetParameters(parameters);

        // The message as CPI's parser reads it: bytes by their own encoding (byte order mark, XML declaration), text as it
        // is. Saxon applies the stylesheet's xsl:strip-space to it when the transformation starts
        var builder = Engine.NewDocumentBuilder();
        XdmNode source;
        using (var reader = exchange.IsBinary
                   ? XmlReader.Create(new MemoryStream(exchange.BodyBytes, writable: false), SafeReading)
                   : XmlReader.Create(new StringReader(exchange.Body), SafeReading))
        {
            source = builder.Build(reader);
        }

        transformer.GlobalContextItem = source;
        if (output == XsltOutput.String)
        {
            var text = new StringWriter();
            transformer.ApplyTemplates(source, Engine.NewSerializer(text));
            exchange.Body = text.ToString();
        }
        else
        {
            using var bytes = new MemoryStream();
            transformer.ApplyTemplates(source, Engine.NewSerializer(bytes));
            exchange.BodyBytes = bytes.ToArray();
        }
    }

    private static Processor NewEngine()
    {
        var engine = new Processor(false);
        engine.RegisterExtensionFunction(new ExchangeFunction("setHeader"));
        engine.RegisterExtensionFunction(new ExchangeFunction("setProperty"));
        // Nothing outside the embedded mapping files: no file or URL (also not through fn:transform), no collection, and
        // none of the function app's environment variables (its settings)
        engine.SetProperty(Feature.ALLOWED_PROTOCOLS, "ai2dev-mapping");
        engine.CollectionFinder = uri => throw new InvalidOperationException($"A mapping may not read the collection {uri}: only the mapping files embedded in Mappings/");
        engine.SetProperty(Feature.ENVIRONMENT_VARIABLE_RESOLVER, new NoEnvironmentVariables());
        return engine;
    }

    private static XsltExecutable Compile(string mapping)
    {
        var bytes = ReadResource(mapping) ?? throw new InvalidOperationException($"The mapping {mapping} is not in Mappings/");
        var errors = new List<string>();
        var compiler = Engine.NewXsltCompiler();
        compiler.ErrorReporter = error =>
        {
            if (!error.IsWarning)
            {
                errors.Add(error.Message);
            }
        };
        compiler.StylesheetModuleResolver = ReadMappingFile;
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(bytes, writable: false), SafeReading, UriOf(mapping).AbsoluteUri);
            return compiler.Compile(reader);
        }
        catch (Exception e) when (errors.Count > 0)
        {
            throw new InvalidOperationException($"The mapping {mapping} does not compile: {string.Join(" | ", errors)}", e);
        }
    }

    // A header's value as text; else an exchange property's value, with its type (text, number, boolean); else none
    private static XdmValue? ParameterValue(CpiExchange exchange, string name)
    {
        if (exchange.Header(name) is { } header)
        {
            return new XdmAtomicValue(header);
        }

        if (!exchange.Properties.TryGetValue(name, out var property) || property is null)
        {
            return null;
        }

        return property switch
        {
            string text => new XdmAtomicValue(text),
            bool flag => new XdmAtomicValue(flag),
            int or long or short or byte => new XdmAtomicValue(Convert.ToInt64(property, System.Globalization.CultureInfo.InvariantCulture)),
            decimal number => new XdmAtomicValue(number),
            double number => new XdmAtomicValue(number),
            float number => new XdmAtomicValue(number),
            _ => new XdmAtomicValue(Convert.ToString(property, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty)
        };
    }

    // xsl:include / xsl:import, doc() and document(): only the mapping files embedded in Mappings/ (document('') is
    // the stylesheet itself)
    private static IResource ReadMappingFile(ResourceRequest request)
    {
        var uri = request.Uri?.OriginalString ?? string.Empty;
        if (uri.StartsWith(BaseUri, StringComparison.Ordinal))
        {
            var name = Uri.UnescapeDataString(uri[BaseUri.Length..]);
            if (!name.Contains('/') && ReadResource(name) is { } bytes)
            {
                return new XmlReaderResource(Engine.NewDocumentBuilder(), XmlReader.Create(new MemoryStream(bytes, writable: false), SafeReading, UriOf(name).AbsoluteUri));
            }
        }

        throw new InvalidOperationException($"A mapping may read only the mapping files embedded in Mappings/, not {request.RelativeUri ?? uri}");
    }

    private static IResource ReadNothing(ResourceRequest request) =>
        throw new InvalidOperationException($"A mapping may not read {request.RelativeUri ?? request.Uri?.OriginalString}: only the mapping files embedded in Mappings/");

    private static Uri UriOf(string name) => new(BaseUri + Uri.EscapeDataString(name));

    private static byte[]? ReadResource(string name)
    {
        using var stream = typeof(XsltMapping).Assembly.GetManifestResourceStream($"Mappings/{name}");
        if (stream is null)
        {
            return null;
        }

        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    /// <summary>environment-variable() / available-environment-variables(): none (the function app's settings stay out).</summary>
    private sealed class NoEnvironmentVariables : global::Saxon.Hej.lib.EnvironmentVariableResolver
    {
        public ISet<string> getAvailableEnvironmentVariables() => new HashSet<string>();

        public string getEnvironmentVariable(string name) => null!;
    }

    /// <summary>
    /// cpi:setHeader($exchange, name, value) / cpi:setProperty($exchange, name, value): sets a header / exchange property
    /// of the message to the string value of value (one item); returns nothing.
    /// </summary>
    private sealed class ExchangeFunction(string name) : ExtensionFunctionDefinition
    {
        private static XdmSequenceType AnyItems => new(XdmAnyItemType.Instance, '*');

        public override QName FunctionName => new(CpiNamespace, name);

        public override int MinimumNumberOfArguments => 3;

        public override int MaximumNumberOfArguments => 3;

        public override XdmSequenceType[] ArgumentTypes => [AnyItems, AnyItems, AnyItems];

        public override XdmSequenceType ResultType(XdmSequenceType[] argumentTypes) => AnyItems;

        public override ExtensionFunctionCall MakeFunctionCall() => new SetCall(name);

        private sealed class SetCall(string name) : ExtensionFunctionCall
        {
            public override XdmValue Call(XdmValue[] arguments, DynamicContext context)
            {
                if (arguments[0].Count != 1 || arguments[0].ItemAt(0) is not XdmExternalObject { } holder || holder.GetObject() is not CpiExchange exchange)
                {
                    throw new InvalidOperationException($"cpi:{name} takes the message first: declare <xsl:param name=\"exchange\"/> and pass $exchange");
                }

                var key = One(arguments[1], "name");
                var value = One(arguments[2], "value");
                if (name == "setHeader")
                {
                    exchange.Headers[key] = value;
                }
                else
                {
                    exchange.Properties[key] = value;
                }

                return XdmEmptySequence.Instance;
            }

            private string One(XdmValue value, string what) => value.Count == 1
                ? value.ItemAt(0).StringValue
                : throw new InvalidOperationException($"cpi:{name}: the {what} must be one item, not {value.Count}");
        }
    }
}
