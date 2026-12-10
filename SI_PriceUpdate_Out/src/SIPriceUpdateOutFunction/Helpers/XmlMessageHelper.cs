using System;
using System.Xml.Linq;

namespace SIPriceUpdateOutFunction;

public static class XmlMessageHelper
{
    public static string ValidateXml(string body)
    {
        try
        {
            var document = XDocument.Parse(body);
            if (document.Root is null)
            {
                throw new InvalidMessageException("XML payload has no root element.");
            }

            return document.Root.ToString(SaveOptions.DisableFormatting);
        }
        catch (InvalidMessageException)
        {
            throw;
        }
        catch (Exception exception)
        {
            throw new InvalidMessageException("Payload is not valid XML.", exception);
        }
    }
}