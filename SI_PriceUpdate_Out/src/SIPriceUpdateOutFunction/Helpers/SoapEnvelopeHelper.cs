using System.Xml.Linq;

namespace SIPriceUpdateOutFunction;

public static class SoapEnvelopeHelper
{
    public static string WrapSoap11Body(string bodyXml)
    {
        var payload = XElement.Parse(bodyXml);
        XNamespace soap = "http://schemas.xmlsoap.org/soap/envelope/";

        var document = new XDocument(
            new XElement(
                soap + "Envelope",
                new XAttribute(XNamespace.Xmlns + "soap", soap.NamespaceName),
                new XElement(soap + "Body", payload)));

        return document.ToString(SaveOptions.DisableFormatting);
    }
}
