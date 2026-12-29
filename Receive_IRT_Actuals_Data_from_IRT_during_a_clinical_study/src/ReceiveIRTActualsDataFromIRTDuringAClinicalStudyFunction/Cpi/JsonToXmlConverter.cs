using System.Text;
using System.Text.Json;
using System.Xml;

namespace ReceiveIRTActualsDataFromIRTDuringAClinicalStudyFunction;

/// <summary>
/// CPI's JSON to XML Converter step, following SAP's documented conversion rules and limitations
/// ("Conversion Rules for JSON to XML Conversion", "Limitations for JSON to XML Conversion"):
///   - a member becomes an element; an array becomes repeated elements of the member's name;
///   - a member named "@name" becomes an attribute and must come before the other members of its object;
///     a member named "$" is the text of an element that has attributes;
///   - a null member becomes an empty element; "@name": null is an error;
///   - the JSON must start with an object; without "Add XML Root Element" that object must have exactly one member;
///   - with namespace mapping, "prefix{separator}name" becomes the element name in the prefix's namespace, and the
///     prefixes are declared on the root element; a prefix with no namespace keeps the full name;
///   - the result is UTF-8 with the XML declaration &lt;?xml version='1.0' encoding='UTF-8'?&gt;.
/// Not documented by SAP, so refused here instead of guessed: an array directly inside an array.
/// Added by the build: never write or change it.
/// </summary>
public static class JsonToXmlConverter
{
    /// <param name="json">the message body</param>
    /// <param name="rootElementName">the root element's name when the step adds one ("Add XML Root Element"), else null</param>
    /// <param name="rootElementNamespace">the added root element's namespace, if any</param>
    /// <param name="namespaceMapping">JSON prefix → XML namespace ("Use Namespace Mapping"), or null</param>
    /// <param name="separator">the JSON prefix separator (":" by default)</param>
    public static string Convert(
        string json,
        string? rootElementName = null,
        string? rootElementNamespace = null,
        IReadOnlyDictionary<string, string>? namespaceMapping = null,
        string separator = ":")
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = false, CommentHandling = JsonCommentHandling.Disallow });
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonXmlException("The JSON text must start with a JSON object, not an array or a value.");
        }

        var output = new StringBuilder("<?xml version='1.0' encoding='UTF-8'?>");
        var settings = new XmlWriterSettings { OmitXmlDeclaration = true, Indent = false, Encoding = new UTF8Encoding(false), ConformanceLevel = ConformanceLevel.Document };
        var context = new Context(namespaceMapping ?? new Dictionary<string, string>(), separator);
        using (var writer = XmlWriter.Create(output, settings))
        {
            if (!string.IsNullOrEmpty(rootElementName))
            {
                CheckName(rootElementName, "root element");
                if (root.EnumerateObject().FirstOrDefault().Name?.StartsWith('@') == true)
                {
                    throw new JsonXmlException("The root member name starts with the attribute indicator @. An attribute cannot be root.");
                }

                writer.WriteStartElement(rootElementName, rootElementNamespace ?? string.Empty);
                context.DeclarePrefixes(writer);
                WriteMembers(writer, root, context);
                writer.WriteEndElement();
            }
            else
            {
                var members = root.EnumerateObject().ToList();
                if (members.Count != 1)
                {
                    throw new JsonXmlException(members.Count == 0
                        ? "The root JSON object is empty: it must contain exactly one member."
                        : "The root JSON object must contain exactly one member (or the step adds an XML root element).");
                }

                if (members[0].Name.StartsWith('@'))
                {
                    throw new JsonXmlException("The root member name starts with the attribute indicator @. An attribute cannot be root.");
                }

                WriteMember(writer, members[0].Name, members[0].Value, context, declarePrefixes: true);
            }
        }

        return output.ToString();
    }

    private static void WriteMembers(XmlWriter writer, JsonElement element, Context context)
    {
        var contentStarted = false;
        foreach (var member in element.EnumerateObject())
        {
            if (member.Name.StartsWith('@'))
            {
                if (contentStarted)
                {
                    throw new JsonXmlException("Trying to write an attribute when there is no open start element: members starting with @ must come first.");
                }

                WriteAttribute(writer, member.Name[1..], member.Value, context);
                continue;
            }

            contentStarted = true;
            if (member.Name == "$")
            {
                writer.WriteString(ScalarText(member.Value, "$"));
                continue;
            }

            WriteMember(writer, member.Name, member.Value, context, declarePrefixes: false);
        }
    }

    private static void WriteMember(XmlWriter writer, string name, JsonElement value, Context context, bool declarePrefixes)
    {
        if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Array)
                {
                    throw new JsonXmlException($"The member \"{name}\" holds an array inside an array, which CPI's documented rules do not cover.");
                }

                WriteElement(writer, name, item, context, declarePrefixes);
                declarePrefixes = false;
            }

            return;
        }

        WriteElement(writer, name, value, context, declarePrefixes);
    }

    private static void WriteElement(XmlWriter writer, string name, JsonElement value, Context context, bool declarePrefixes)
    {
        var (prefix, local, ns) = context.Split(name);
        if (ns is null)
        {
            writer.WriteStartElement(local);
        }
        else
        {
            writer.WriteStartElement(prefix, local, ns);
        }

        if (declarePrefixes)
        {
            context.DeclarePrefixes(writer);
        }

        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                WriteMembers(writer, value, context);
                break;
            case JsonValueKind.Null:
                break;
            default:
                writer.WriteString(ScalarText(value, name));
                break;
        }

        writer.WriteEndElement();
    }

    private static void WriteAttribute(XmlWriter writer, string name, JsonElement value, Context context)
    {
        if (value.ValueKind == JsonValueKind.Null)
        {
            throw new JsonXmlException($"Conversion of \"@{name}\": null to XML is not supported.");
        }

        var (prefix, local, ns) = context.Split(name);
        if (ns is null)
        {
            writer.WriteAttributeString(local, ScalarText(value, "@" + name));
        }
        else
        {
            writer.WriteAttributeString(prefix, local, ns, ScalarText(value, "@" + name));
        }
    }

    // A string, number or boolean as text: a number keeps the text it has in the JSON
    private static string ScalarText(JsonElement value, string name) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() ?? string.Empty,
        JsonValueKind.Number => value.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Null => string.Empty,
        _ => throw new JsonXmlException($"The member \"{name}\" must hold a value here, not an object or an array.")
    };

    private static void CheckName(string name, string what)
    {
        try
        {
            XmlConvert.VerifyNCName(name);
        }
        catch (XmlException)
        {
            throw new JsonXmlException($"\"{name}\" is no valid XML name for the {what}.");
        }

        if (name.StartsWith("xml", StringComparison.OrdinalIgnoreCase))
        {
            throw new JsonXmlException($"\"{name}\" is no valid XML name for the {what}: names cannot start with xml.");
        }
    }

    private sealed class Context(IReadOnlyDictionary<string, string> mapping, string separator)
    {
        public (string Prefix, string Local, string? Namespace) Split(string name)
        {
            if (mapping.Count > 0 && !string.IsNullOrEmpty(separator))
            {
                var at = name.IndexOf(separator, StringComparison.Ordinal);
                if (at > 0)
                {
                    var prefix = name[..at];
                    var local = name[(at + separator.Length)..];
                    if (mapping.TryGetValue(prefix, out var ns))
                    {
                        CheckName(prefix, "namespace prefix");
                        CheckName(local, "element or attribute");
                        return (prefix, local, ns);
                    }
                }
            }

            // No namespace for the prefix (or no mapping): the full member name is the element name
            CheckName(name, "element or attribute");
            return (string.Empty, name, null);
        }

        public void DeclarePrefixes(XmlWriter writer)
        {
            foreach (var (prefix, ns) in mapping)
            {
                writer.WriteAttributeString("xmlns", prefix, null, ns);
            }
        }
    }
}

/// <summary>The JSON cannot be converted, as CPI's converter refuses it (JsonXmlException in CPI).</summary>
public sealed class JsonXmlException(string message) : Exception(message);
