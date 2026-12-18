using System;
using System.Xml.Linq;

namespace SIPriceUpdateOutFunction;

public static class XmlMessageHelper
{
    public static bool IsWellFormedXml(string xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
        {
            return false;
        }

        try
        {
            _ = XDocument.Parse(xml);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
