using System.Xml.Linq;

namespace SIPriceUpdateOutFunction;

public static class XmlMessageHelper
{
    public static string ValidateAndNormalize(string xml)
    {
        var document = XDocument.Parse(xml, LoadOptions.PreserveWhitespace);
        return document.Root?.ToString(SaveOptions.DisableFormatting) ?? string.Empty;
    }
}