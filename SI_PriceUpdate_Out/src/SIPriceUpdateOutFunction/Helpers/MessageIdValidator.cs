using System.Text.RegularExpressions;

namespace SIPriceUpdateOutFunction;

public static class MessageIdValidator
{
    private static readonly Regex Pattern = new(@"^[A-Za-z0-9._:-]{1,100}$", RegexOptions.Compiled, TimeSpan.FromSeconds(1));

    public static bool IsValid(string value)
    {
        return Pattern.IsMatch(value);
    }
}