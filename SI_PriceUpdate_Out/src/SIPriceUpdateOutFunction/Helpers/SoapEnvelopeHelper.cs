using System;
using System.Linq;
using System.Xml.Linq;

namespace SIPriceUpdateOutFunction;

public static class SoapEnvelopeHelper
{
    private static readonly XNamespace Soap11 = "http://schemas.xmlsoap.org/soap/envelope/";
    private static readonly XNamespace Soap12 = "http://www.w3.org/2003/05/soap-envelope";

    public static bool IsSoapContent(string? contentType, string body)
    {
        if (!string.IsNullOrWhiteSpace(contentType) && contentType.Contains("soap", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        try
        {
            var document = XDocument.Parse(body, LoadOptions.PreserveWhitespace);
            return document.Root?.Name.Namespace == Soap11 || document.Root?.Name.Namespace == Soap12;
        }
        catch
        {
            return false;
        }
    }

    public static string ExtractSoapBodyFirstChild(string soapEnvelope)
    {
        var document = XDocument.Parse(soapEnvelope, LoadOptions.PreserveWhitespace);
        var envelope = document.Root ?? throw new InvalidOperationException("SOAP envelope is missing.");
        var envelopeNamespace = envelope.Name.Namespace;
        if (envelopeNamespace != Soap11 && envelopeNamespace != Soap12)
        {
            throw new InvalidOperationException("SOAP envelope namespace is invalid.");
        }

        var body = envelope.Element(envelopeNamespace + "Body") ?? throw new InvalidOperationException("SOAP Body is missing.");
        var payload = body.Elements().FirstOrDefault() ?? throw new InvalidOperationException("SOAP Body has no payload element.");
        return payload.ToString(SaveOptions.DisableFormatting);
    }

    public static string CreateSoapFault(string requestBody, string faultCodeSuffix, string faultString)
    {
        var document = XDocument.Parse(requestBody, LoadOptions.PreserveWhitespace);
        var envelope = document.Root ?? throw new InvalidOperationException("SOAP envelope is missing.");
        var envelopeNamespace = envelope.Name.Namespace;
        var prefix = envelope.GetPrefixOfNamespace(envelopeNamespace) ?? "soap";

        if (envelopeNamespace == Soap12)
        {
            var fault = new XElement(envelopeNamespace + "Fault",
                new XElement(envelopeNamespace + "Code",
                    new XElement(envelopeNamespace + "Value", $"{prefix}:{faultCodeSuffix}")),
                new XElement(envelopeNamespace + "Reason",
                    new XElement(envelopeNamespace + "Text", faultString)));

            var responseEnvelope = new XElement(envelopeNamespace + "Envelope",
                new XAttribute(XNamespace.Xmlns + prefix, envelopeNamespace.NamespaceName),
                new XElement(envelopeNamespace + "Body", fault));

            return new XDocument(responseEnvelope).ToString(SaveOptions.DisableFormatting);
        }

        var soap11Fault = new XElement(envelopeNamespace + "Fault",
            new XElement("faultcode", $"{prefix}:{faultCodeSuffix}"),
            new XElement("faultstring", faultString));

        var soap11Envelope = new XElement(envelopeNamespace + "Envelope",
            new XAttribute(XNamespace.Xmlns + prefix, envelopeNamespace.NamespaceName),
            new XElement(envelopeNamespace + "Body", soap11Fault));

        return new XDocument(soap11Envelope).ToString(SaveOptions.DisableFormatting);
    }

    public static string GetSoapResponseContentType(string requestBody)
    {
        var document = XDocument.Parse(requestBody, LoadOptions.PreserveWhitespace);
        var envelope = document.Root ?? throw new InvalidOperationException("SOAP envelope is missing.");
        return envelope.Name.Namespace == Soap12 ? "application/soap+xml; charset=utf-8" : "text/xml; charset=utf-8";
    }
}