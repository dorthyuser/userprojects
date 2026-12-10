using System.Xml.Linq;

namespace SICustomerLookupOutFunction;

public static class SoapEnvelopeHelper
{
    private static readonly XNamespace Soap11Namespace = "http://schemas.xmlsoap.org/soap/envelope/";

    public static string WrapSoap11(string messageBody)
    {
        var messageElement = XElement.Parse(messageBody);
        var envelope = new XDocument(
            new XElement(Soap11Namespace + "Envelope",
                new XAttribute(XNamespace.Xmlns + "soap", Soap11Namespace.NamespaceName),
                new XElement(Soap11Namespace + "Body", messageElement)));

        return envelope.ToString(SaveOptions.DisableFormatting);
    }

    public static string ExtractFirstBodyChild(string soapEnvelope)
    {
        var document = XDocument.Parse(soapEnvelope);
        var body = document.Root?.Element(Soap11Namespace + "Body");

        if (body is null)
        {
            throw new InvalidOperationException("SOAP body not found.");
        }

        var firstChild = body.Elements().FirstOrDefault();

        if (firstChild is null)
        {
            throw new InvalidOperationException("SOAP body does not contain a payload element.");
        }

        return firstChild.ToString(SaveOptions.DisableFormatting);
    }
}