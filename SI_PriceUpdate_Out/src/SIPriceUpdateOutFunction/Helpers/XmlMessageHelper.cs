using System.Xml.Linq;

namespace SIPriceUpdateOutFunction;

public static class XmlMessageHelper
{
    public static string NormalizeXml(string xml)
    {
        try
        {
            var document = XDocument.Parse(xml, LoadOptions.PreserveWhitespace);
            if (document.Root is null)
            {
                throw new InvalidMessageException("XML document has no root element.");
            }

            return document.Root.ToString(SaveOptions.DisableFormatting);
        }
        catch (InvalidMessageException)
        {
            throw;
        }
        catch
        {
            throw new InvalidMessageException("Message is not valid XML.");
        }
    }
}