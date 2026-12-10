using System;
using System.Linq;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;

namespace SIPriceUpdateOutFunction;

public static class SoapEnvelopeHelper
{
    private static readonly XNamespace Soap11Namespace = "http://schemas.xmlsoap.org/soap/envelope/";
    private static readonly XNamespace Soap12Namespace = "http://www.w3.org/2003/05/soap-envelope";
    private static ILogger? _logger;

    public static void ConfigureLogger(ILogger logger)
    {
        _logger = logger;
    }

    public static bool IsSoapContentType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
        {
            return false;
        }

        return contentType.Contains("text/xml", StringComparison.OrdinalIgnoreCase)
            || contentType.Contains("application/soap+xml", StringComparison.OrdinalIgnoreCase);
    }

    public static bool LooksLikeSoapEnvelope(string xml)
    {
        try
        {
            var document = XDocument.Parse(xml, LoadOptions.PreserveWhitespace);
            var root = document.Root;
            return root is not null
                && root.Name.LocalName == "Envelope"
                && (root.Name.Namespace == Soap11Namespace || root.Name.Namespace == Soap12Namespace);
        }
        catch
        {
            return false;
        }
    }

    public static string ExtractBodyFirstChild(string soapXml)
    {
        var document = XDocument.Parse(soapXml, LoadOptions.PreserveWhitespace);
        var root = document.Root;
        if (root is null || root.Name.LocalName != "Envelope")
        {
            throw new InvalidMessageException("SOAP envelope is missing.");
        }

        var body = root.Elements().FirstOrDefault(e => e.Name.LocalName == "Body");
        if (body is null)
        {
            throw new InvalidMessageException("SOAP body is missing.");
        }

        var firstChild = body.Elements().FirstOrDefault();
        if (firstChild is null)
        {
            throw new InvalidMessageException("SOAP body has no payload.");
        }

        return firstChild.ToString(SaveOptions.DisableFormatting);
    }

    public static string WrapSoap11Body(string innerXml)
    {
        var payload = XElement.Parse(innerXml, LoadOptions.PreserveWhitespace);
        var envelope = new XElement(
            Soap11Namespace + "Envelope",
            new XAttribute(XNamespace.Xmlns + "soap", Soap11Namespace.NamespaceName),
            new XElement(Soap11Namespace + "Body", payload));

        return new XDocument(envelope).ToString(SaveOptions.DisableFormatting);
    }

    public static string CreateSoapFault(string requestBody, string faultCodeSuffix, string faultString)
    {
        var soapNamespace = DetectSoapNamespace(requestBody);
        var prefix = DetectSoapPrefix(requestBody, soapNamespace);

        var envelope = new XElement(
            soapNamespace + "Envelope",
            new XAttribute(XNamespace.Xmlns + prefix, soapNamespace.NamespaceName),
            new XElement(
                soapNamespace + "Body",
                new XElement(
                    soapNamespace + "Fault",
                    new XElement("faultcode", $"{prefix}:{faultCodeSuffix}"),
                    new XElement("faultstring", faultString))));

        return new XDocument(envelope).ToString(SaveOptions.DisableFormatting);
    }

    public static string GetSoapFaultContentType(string requestBody)
    {
        var soapNamespace = DetectSoapNamespace(requestBody);
        return soapNamespace == Soap12Namespace ? "application/soap+xml" : "text/xml";
    }

    private static XNamespace DetectSoapNamespace(string requestBody)
    {
        try
        {
            var document = XDocument.Parse(requestBody, LoadOptions.PreserveWhitespace);
            var root = document.Root;
            if (root is not null && root.Name.LocalName == "Envelope")
            {
                if (root.Name.Namespace == Soap12Namespace)
                {
                    return Soap12Namespace;
                }

                if (root.Name.Namespace == Soap11Namespace)
                {
                    return Soap11Namespace;
                }
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Failed to detect SOAP namespace from request body while creating a SOAP fault");
        }

        return Soap11Namespace;
    }

    private static string DetectSoapPrefix(string requestBody, XNamespace soapNamespace)
    {
        try
        {
            var document = XDocument.Parse(requestBody, LoadOptions.PreserveWhitespace);
            var root = document.Root;
            if (root is null)
            {
                return "soap";
            }

            var attribute = root.Attributes().FirstOrDefault(a => a.IsNamespaceDeclaration && string.Equals(a.Value, soapNamespace.NamespaceName, StringComparison.Ordinal));
            if (attribute is null)
            {
                return "soap";
            }

            return attribute.Name.LocalName == "xmlns" ? "soap" : attribute.Name.LocalName;
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Failed to detect SOAP prefix from request body while creating a SOAP fault");
            return "soap";
        }
    }
}
