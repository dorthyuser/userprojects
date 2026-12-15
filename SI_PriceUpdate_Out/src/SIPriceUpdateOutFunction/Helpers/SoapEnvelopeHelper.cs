using System.Xml.Linq;

namespace SIPriceUpdateOutFunction;

public static class SoapEnvelopeHelper
{
    public static string WrapBody(string xmlBody)
    {
        var payload = XElement.Parse(xmlBody);
        XNamespace soap = "http://schemas.xmlsoap.org/soap/envelope/";

        var envelope = new XDocument(
            new XElement(soap + "Envelope",
                new XAttribute(XNamespace.Xmlns + "soap", soap.NamespaceName),
                new XElement(soap + "Body", payload)));

        return envelope.ToString(SaveOptions.DisableFormatting);
    }
}