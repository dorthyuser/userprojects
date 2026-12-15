using System.Xml.Linq;

namespace SIPriceUpdateOutFunction;

public static class XmlMessageHelper
{
    public static string NormalizeXml(string xml)
    {
        try
        {
            var document = XDocument.Parse(xml);
            if (document.Root is null)
            {
                throw new InvalidMessageException("Request body is not valid XML.");
            }

            return document.Root.ToString(SaveOptions.DisableFormatting);
        }
        catch (InvalidMessageException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidMessageException("Request body is not valid XML.", ex);
        }
    }
}