namespace Ai2Dev.SICustomerLookupOut.Functions
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;
    using System.Xml;
    using System.Xml.Linq;
    using Microsoft.Azure.Functions.Extensions.Workflows;
    using Microsoft.Azure.Functions.Worker;

    /// <summary>
    /// The SOAP envelope of a SOAP sender's or receiver's message, as PI/PO's SOAP adapter reads and writes it: the
    /// payload is the Body's one child; an answer goes back in a SOAP 1.1 envelope. A message that is no SOAP envelope
    /// fails the step (the workflow answers a SOAP fault). Added by AI2Dev's build: never change it.
    /// </summary>
    public class Soap
    {
        private const string Soap11 = "http://schemas.xmlsoap.org/soap/envelope/";
        private const string Soap12 = "http://www.w3.org/2003/05/soap-envelope";

        private static readonly XmlReaderSettings SafeReading = new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };

        [Function("SoapBody")]
        public Task<string> Body([WorkflowActionTrigger] string message)
        {
            XDocument document;
            using (var reader = XmlReader.Create(new StringReader(message), SafeReading))
            {
                document = XDocument.Load(reader);
            }

            var envelope = document.Root;
            if (envelope is null || envelope.Name.LocalName != "Envelope" || (envelope.Name.NamespaceName != Soap11 && envelope.Name.NamespaceName != Soap12))
            {
                throw new InvalidOperationException("The message is not a SOAP envelope");
            }

            var body = envelope.Elements().FirstOrDefault(e => e.Name.LocalName == "Body" && e.Name.Namespace == envelope.Name.Namespace)
                ?? throw new InvalidOperationException("The SOAP envelope has no Body");
            var payload = body.Elements().FirstOrDefault() ?? throw new InvalidOperationException("The SOAP Body is empty");
            if (payload.Name.LocalName == "Fault" && payload.Name.Namespace == envelope.Name.Namespace)
            {
                throw new InvalidOperationException("The SOAP message is a fault");
            }

            return Task.FromResult(payload.ToString(SaveOptions.DisableFormatting));
        }

        [Function("SoapEnvelope")]
        public Task<string> Envelope([WorkflowActionTrigger] string payload)
        {
            XElement content;
            using (var reader = XmlReader.Create(new StringReader(payload), SafeReading))
            {
                content = XElement.Load(reader);
            }

            XNamespace soap = Soap11;
            var envelope = new XElement(soap + "Envelope", new XAttribute(XNamespace.Xmlns + "soapenv", Soap11), new XElement(soap + "Header"), new XElement(soap + "Body", content));
            return Task.FromResult(envelope.ToString(SaveOptions.DisableFormatting));
        }
    }
}
