using System.Xml.Linq;

namespace SICustomerLookupOutFunction;

public static class XmlMessageHelper
{
    private static readonly XNamespace Soap11Namespace = "http://schemas.xmlsoap.org/soap/envelope/";
    private static readonly XNamespace Soap12Namespace = "http://www.w3.org/2003/05/soap-envelope";

    public static string ExtractInboundMessage(string body, string? contentType)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            throw new InvalidOperationException("Request body is empty.");
        }

        if (!string.IsNullOrWhiteSpace(contentType) && contentType.StartsWith("application/soap+xml", StringComparison.OrdinalIgnoreCase))
        {
            return ExtractSoapBodyChild(body, Soap12Namespace);
        }

        if (!string.IsNullOrWhiteSpace(contentType) && contentType.StartsWith("text/xml", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                return ExtractSoapBodyChild(body, Soap11Namespace);
            }
            catch
            {
                return ParseXml(body);
            }
        }

        return ParseXml(body);
    }

    private static string ExtractSoapBodyChild(string body, XNamespace soapNamespace)
    {
        var document = XDocument.Parse(body);
        var envelope = document.Root;

        if (envelope is null || envelope.Name != soapNamespace + "Envelope")
        {
            throw new InvalidOperationException("SOAP envelope not found.");
        }

        var bodyElement = envelope.Element(soapNamespace + "Body");

        if (bodyElement is null)
        {
            throw new InvalidOperationException("SOAP body not found.");
        }

        var firstChild = bodyElement.Elements().FirstOrDefault();

        if (firstChild is null)
        {
            throw new InvalidOperationException("SOAP body does not contain a payload element.");
        }

        return firstChild.ToString(SaveOptions.DisableFormatting);
    }

    private static string ParseXml(string body)
    {
        var document = XDocument.Parse(body);
        return document.Root?.ToString(SaveOptions.DisableFormatting)
            ?? throw new InvalidOperationException("XML root element not found.");
    }
}