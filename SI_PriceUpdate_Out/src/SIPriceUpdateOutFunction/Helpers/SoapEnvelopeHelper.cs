using System.Xml.Linq;

namespace SIPriceUpdateOutFunction;

public static class SoapEnvelopeHelper
{
    public static readonly XNamespace Soap11Namespace = "http://schemas.xmlsoap.org/soap/envelope/";
    public static readonly XNamespace Soap12Namespace = "http://www.w3.org/2003/05/soap-envelope";

    public static bool IsSoapContentType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType))
        {
            return false;
        }

        return contentType.Contains("text/xml", StringComparison.OrdinalIgnoreCase)
            || contentType.Contains("application/soap+xml", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsSoapEnvelope(string body)
    {
        try
        {
            var document = XDocument.Parse(body);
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

    public static string ExtractBodyFirstChild(string body, out XNamespace soapNamespace)
    {
        XDocument document;
        try
        {
            document = XDocument.Parse(body);
        }
        catch (Exception ex)
        {
            throw new InvalidMessageException("Request body is not valid XML.", ex);
        }

        var envelope = document.Root;
        if (envelope is null || envelope.Name.LocalName != "Envelope")
        {
            throw new InvalidMessageException("SOAP envelope is missing.");
        }

        soapNamespace = envelope.Name.Namespace;
        if (soapNamespace != Soap11Namespace && soapNamespace != Soap12Namespace)
        {
            throw new InvalidMessageException("SOAP envelope is missing.");
        }

        var bodyElement = envelope.Element(soapNamespace + "Body");
        var payload = bodyElement?.Elements().FirstOrDefault();
        if (payload is null)
        {
            throw new InvalidMessageException("SOAP Body has no payload element.");
        }

        return payload.ToString(SaveOptions.DisableFormatting);
    }

    public static string CreateFault(XNamespace soapNamespace, string faultCodeSuffix, string faultString)
    {
        if (soapNamespace == Soap12Namespace)
        {
            var envelope12 = new XElement(soapNamespace + "Envelope",
                new XAttribute(XNamespace.Xmlns + "soap", soapNamespace.NamespaceName),
                new XElement(soapNamespace + "Body",
                    new XElement(soapNamespace + "Fault",
                        new XElement(soapNamespace + "Code",
                            new XElement(soapNamespace + "Value", $"soap:{faultCodeSuffix}")),
                        new XElement(soapNamespace + "Reason",
                            new XElement(soapNamespace + "Text", faultString)))));

            return new XDocument(envelope12).ToString(SaveOptions.DisableFormatting);
        }

        var envelope11 = new XElement(soapNamespace + "Envelope",
            new XAttribute(XNamespace.Xmlns + "soap", soapNamespace.NamespaceName),
            new XElement(soapNamespace + "Body",
                new XElement(soapNamespace + "Fault",
                    new XElement("faultcode", $"soap:{faultCodeSuffix}"),
                    new XElement("faultstring", faultString))));

        return new XDocument(envelope11).ToString(SaveOptions.DisableFormatting);
    }

    public static string WrapBody(string soapAction, string bodyXml)
    {
        var payload = XElement.Parse(bodyXml);
        var envelope = new XElement(Soap11Namespace + "Envelope",
            new XAttribute(XNamespace.Xmlns + "soap", Soap11Namespace.NamespaceName),
            new XElement(Soap11Namespace + "Body", payload));

        return new XDocument(envelope).ToString(SaveOptions.DisableFormatting);
    }
}