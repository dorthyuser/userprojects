using System;
using System.Linq;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;

namespace SIPriceUpdateOutFunction;

public static class SoapEnvelopeHelper
{
    private const string Soap11Namespace = "http://schemas.xmlsoap.org/soap/envelope/";
    private const string Soap12Namespace = "http://www.w3.org/2003/05/soap-envelope";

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
            return document.Root is not null
                && document.Root.Name.LocalName == "Envelope"
                && (document.Root.Name.NamespaceName == Soap11Namespace || document.Root.Name.NamespaceName == Soap12Namespace);
        }
        catch
        {
            return false;
        }
    }

    public static string ExtractBodyFirstChild(string body)
    {
        try
        {
            var document = XDocument.Parse(body);
            var envelope = document.Root;
            if (envelope is null || envelope.Name.LocalName != "Envelope")
            {
                throw new InvalidMessageException("SOAP envelope is missing.");
            }

            var bodyElement = envelope.Elements().FirstOrDefault(element => element.Name.LocalName == "Body");
            if (bodyElement is null)
            {
                throw new InvalidMessageException("SOAP Body is missing.");
            }

            var payload = bodyElement.Elements().FirstOrDefault();
            if (payload is null)
            {
                throw new InvalidMessageException("SOAP Body has no payload element.");
            }

            return payload.ToString(SaveOptions.DisableFormatting);
        }
        catch (InvalidMessageException)
        {
            throw;
        }
        catch (Exception exception)
        {
            throw new InvalidMessageException("SOAP message is invalid XML.", exception);
        }
    }

    public static string DetectSoapNamespace(string body)
    {
        try
        {
            var document = XDocument.Parse(body);
            var rootNamespace = document.Root?.Name.NamespaceName;
            if (rootNamespace == Soap12Namespace)
            {
                return Soap12Namespace;
            }
        }
        catch (Exception exception)
        {
            Logger.Instance?.LogError(exception, "Failed to detect SOAP namespace from inbound message. Falling back to SOAP 1.1.");
        }

        return Soap11Namespace;
    }

    public static string CreateSoapFault(string soapNamespace, string faultCodeLocalName, string faultString)
    {
        XNamespace soap = soapNamespace;
        var prefix = "soap";

        var envelope = new XElement(soap + "Envelope",
            new XAttribute(XNamespace.Xmlns + prefix, soapNamespace),
            new XElement(soap + "Body",
                new XElement(soap + "Fault",
                    new XElement("faultcode", $"{prefix}:{faultCodeLocalName}"),
                    new XElement("faultstring", faultString))));

        return new XDocument(envelope).ToString(SaveOptions.DisableFormatting);
    }

    public static string WrapSoap11Body(string body)
    {
        try
        {
            var payload = XElement.Parse(body);
            XNamespace soap = Soap11Namespace;
            var envelope = new XElement(soap + "Envelope",
                new XAttribute(XNamespace.Xmlns + "soap", Soap11Namespace),
                new XElement(soap + "Body", payload));
            return new XDocument(envelope).ToString(SaveOptions.DisableFormatting);
        }
        catch (Exception exception)
        {
            throw new InvalidMessageException("SOAP payload is invalid XML.", exception);
        }
    }

    public static void SetLogger(ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        Logger.Instance = logger;
    }

    private static class Logger
    {
        public static ILogger? Instance { get; set; }
    }
}
