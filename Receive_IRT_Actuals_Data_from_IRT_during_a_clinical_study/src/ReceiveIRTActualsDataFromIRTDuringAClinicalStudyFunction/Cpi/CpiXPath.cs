using System.Globalization;
using System.Xml;
using System.Xml.XPath;

namespace ReceiveIRTActualsDataFromIRTDuringAClinicalStudyFunction;

/// <summary>
/// The value of an XPath on the message body, as a Content Modifier's XPath entry with data type java.lang.String
/// takes it: the string value of the first node found (an empty string when none is), or the text of a string,
/// number or boolean result. Namespace prefixes come from the integration flow's runtime configuration
/// ("xmlns:ns1=http://..."). .NET evaluates XPath 1.0; CPI evaluates XPath 3.1 — an expression that needs more than
/// XPath 1.0 fails here, it is never guessed. Added by the build: never write or change it.
/// </summary>
public static class CpiXPath
{
    private static readonly XmlReaderSettings SafeReading = new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };

    public static string Evaluate(string xml, string xpath, IReadOnlyDictionary<string, string>? namespaces = null)
    {
        using var reader = XmlReader.Create(new StringReader(xml), SafeReading);
        var navigator = new XPathDocument(reader).CreateNavigator();
        var expression = XPathExpression.Compile(xpath);
        if (namespaces is { Count: > 0 })
        {
            var manager = new XmlNamespaceManager(navigator.NameTable);
            foreach (var (prefix, uri) in namespaces)
            {
                manager.AddNamespace(prefix, uri);
            }

            expression.SetContext(manager);
        }

        var result = navigator.Evaluate(expression);
        return result switch
        {
            XPathNodeIterator nodes => nodes.MoveNext() && nodes.Current is not null ? nodes.Current.Value : string.Empty,
            double number => number.ToString(CultureInfo.InvariantCulture),
            bool flag => flag ? "true" : "false",
            _ => result?.ToString() ?? string.Empty
        };
    }

    /// <summary>
    /// A Router's XML condition: true when the XPath finds a node (an empty one too, such as &lt;Error/&gt;) or is
    /// true — XPath's own boolean(): a node set that is not empty, true, a number other than 0 / NaN, a non-empty text.
    /// </summary>
    public static bool Matches(string xml, string xpath, IReadOnlyDictionary<string, string>? namespaces = null)
    {
        using var reader = XmlReader.Create(new StringReader(xml), SafeReading);
        var navigator = new XPathDocument(reader).CreateNavigator();
        var expression = XPathExpression.Compile(xpath);
        if (namespaces is { Count: > 0 })
        {
            var manager = new XmlNamespaceManager(navigator.NameTable);
            foreach (var (prefix, uri) in namespaces)
            {
                manager.AddNamespace(prefix, uri);
            }

            expression.SetContext(manager);
        }

        return navigator.Evaluate(expression) switch
        {
            XPathNodeIterator nodes => nodes.MoveNext(),
            bool flag => flag,
            double number => number != 0 && !double.IsNaN(number),
            string text => text.Length > 0,
            _ => false
        };
    }

    /// <summary>
    /// A Filter step (SAP: Define Filter): the body becomes what the XPath selects — "Node": the first
    /// node found, "Nodelist": every node found, one after another (several elements give several roots, as SAP
    /// documents it). An element is written as it is in the message (no declaration, no reformatting, its namespace
    /// declarations kept); a text node or attribute gives its text; "/" gives the whole document. Nothing found gives an
    /// empty body. The value types String, Integer and Boolean are not supported here.
    /// </summary>
    public static string Filter(string xml, string xpath, string valueType, IReadOnlyDictionary<string, string>? namespaces = null)
    {
        var type = (valueType ?? string.Empty).Trim();
        var all = type.Equals("Nodelist", StringComparison.OrdinalIgnoreCase);
        if (!all && !type.Equals("Node", StringComparison.OrdinalIgnoreCase))
        {
            throw new NotSupportedException($"The Filter value type \"{valueType}\" is not supported by this helper (Node and Nodelist are)");
        }

        using var reader = XmlReader.Create(new StringReader(xml), SafeReading);
        var navigator = new XPathDocument(reader, XmlSpace.Preserve).CreateNavigator();
        var expression = XPathExpression.Compile(xpath);
        if (namespaces is { Count: > 0 })
        {
            var manager = new XmlNamespaceManager(navigator.NameTable);
            foreach (var (prefix, uri) in namespaces)
            {
                manager.AddNamespace(prefix, uri);
            }

            expression.SetContext(manager);
        }

        if (navigator.Evaluate(expression) is not XPathNodeIterator nodes)
        {
            throw new InvalidOperationException($"The Filter XPath \"{xpath}\" gives a value, not nodes (value type {valueType})");
        }

        var output = new System.Text.StringBuilder();
        var settings = new XmlWriterSettings { OmitXmlDeclaration = true, Indent = false, ConformanceLevel = ConformanceLevel.Fragment, NewLineHandling = NewLineHandling.None };
        while (nodes.MoveNext())
        {
            var node = nodes.Current!;
            if (node.NodeType is XPathNodeType.Element or XPathNodeType.Root)
            {
                using var writer = XmlWriter.Create(output, settings);
                if (node.NodeType == XPathNodeType.Root)
                {
                    var child = node.Clone();
                    if (child.MoveToFirstChild())
                    {
                        do
                        {
                            child.WriteSubtree(writer);
                        }
                        while (child.MoveToNext());
                    }
                }
                else
                {
                    node.WriteSubtree(writer);
                }
            }
            else
            {
                output.Append(node.Value);
            }

            if (!all)
            {
                break;
            }
        }

        return output.ToString();
    }

    /// <summary>The runtime configuration's namespace mapping ("xmlns:p1=uri1;xmlns:p2=uri2") as prefix → namespace.</summary>
    public static IReadOnlyDictionary<string, string> NamespaceMapping(string? mapping)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in (mapping ?? string.Empty).Split([';', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var at = part.IndexOf('=');
            if (at <= 0)
            {
                continue;
            }

            var prefix = part[..at].Trim();
            if (prefix.StartsWith("xmlns:", StringComparison.Ordinal))
            {
                prefix = prefix["xmlns:".Length..];
            }

            result[prefix] = part[(at + 1)..].Trim();
        }

        return result;
    }
}
