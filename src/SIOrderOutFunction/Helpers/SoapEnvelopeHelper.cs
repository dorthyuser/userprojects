using System.Xml.Linq;

namespace SIOrderOutFunction;

public static class SoapEnvelopeHelper
{
    private static readonly XNamespace Soap11Namespace = "http://schemas.xmlsoap.org/soap/envelope/";
    private static readonly XNamespace Soap12Namespace = "http://www.w3.org/2003/05/soap-envelope";

    public static bool IsSoapContentType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
        {
            return false;
        }

        return contentType.Contains("text/xml", StringComparison.OrdinalIgnoreCase)
            || contentType.Contains("application/soap+xml", StringComparison.OrdinalIgnoreCase);
    }

    public static XElement ExtractFirstBodyChild(string soapXml)
    {
        var document = XDocument.Parse(soapXml);
        var envelope = document.Root ?? throw new InvalidOperationException("SOAP envelope is missing.");
        var envelopeNamespace = envelope.Name.Namespace;

        if (envelopeNamespace != Soap11Namespace && envelopeNamespace != Soap12Namespace)
        {
            throw new InvalidOperationException("SOAP envelope namespace is invalid.");
        }

        var body = envelope.Element(envelopeNamespace + "Body") ?? throw new InvalidOperationException("SOAP body is missing.");
        return body.Elements().FirstOrDefault() ?? throw new InvalidOperationException("SOAP body has no payload.");
    }

    public static string WrapBodyContent(string xmlBodyContent, SoapVersion soapVersion)
    {
        var payload = XElement.Parse(xmlBodyContent);
        var envelopeNamespace = soapVersion == SoapVersion.Soap12 ? Soap12Namespace : Soap11Namespace;
        var envelope = new XDocument(
            new XElement(envelopeNamespace + "Envelope",
                new XAttribute(XNamespace.Xmlns + "soap", envelopeNamespace.NamespaceName),
                new XElement(envelopeNamespace + "Body", payload)));

        return envelope.ToString(SaveOptions.DisableFormatting);
    }

    public static string CreateSoap11Fault(string message)
    {
        var envelope = new XDocument(
            new XElement(Soap11Namespace + "Envelope",
                new XAttribute(XNamespace.Xmlns + "soap", Soap11Namespace.NamespaceName),
                new XElement(Soap11Namespace + "Body",
                    new XElement(Soap11Namespace + "Fault",
                        new XElement("faultcode", "soap:Server"),
                        new XElement("faultstring", message)))));

        return envelope.ToString(SaveOptions.DisableFormatting);
    }

    public static string GetSoapResponseContentType(string? requestContentType)
    {
        if (!string.IsNullOrWhiteSpace(requestContentType) && requestContentType.Contains("application/soap+xml", StringComparison.OrdinalIgnoreCase))
        {
            return "application/soap+xml; charset=utf-8";
        }

        return "text/xml; charset=utf-8";
    }
}