using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ReceiveIRTActualsDataFromIRTDuringAClinicalStudyFunction;

/// <summary>
/// Java and Groovy library calls a CPI Groovy script uses, with their exact results, so a translated script gives the
/// same text as the original. .NET's look-alikes differ (Uri.EscapeDataString, string.Split, Regex.Split,
/// Regex.Replace's replacement text). Added by the build: never write or change it.
/// </summary>
public static class JavaCompat
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// java.net.URLEncoder.encode(text, "UTF-8"): letters, digits and . - * _ stay; a space becomes +; every other
    /// character becomes %XX of its UTF-8 bytes (upper-case hex).
    /// </summary>
    public static string UrlEncode(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length * 3);
        foreach (var b in Encoding.UTF8.GetBytes(text))
        {
            var c = (char)b;
            if (c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '.' or '-' or '*' or '_')
            {
                builder.Append(c);
            }
            else if (c == ' ')
            {
                builder.Append('+');
            }
            else
            {
                builder.Append('%').Append(b.ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        return builder.ToString();
    }

    /// <summary>java.net.URLDecoder.decode(text, "UTF-8"): + becomes a space, %XX its byte.</summary>
    public static string UrlDecode(string? text) => string.IsNullOrEmpty(text) ? string.Empty : Uri.UnescapeDataString(text.Replace('+', ' '));

    /// <summary>
    /// Groovy's text.tokenize(delimiters) (java.util.StringTokenizer): EVERY character of delimiters is a delimiter, and
    /// empty tokens are dropped. tokenize() with no argument splits on whitespace (" \t\n\r\f").
    /// </summary>
    public static List<string> Tokenize(string text, string delimiters = " \t\n\r\f")
    {
        var tokens = new List<string>();
        var current = new StringBuilder();
        foreach (var c in text)
        {
            if (delimiters.IndexOf(c) >= 0)
            {
                if (current.Length > 0)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }
            }
            else
            {
                current.Append(c);
            }
        }

        if (current.Length > 0)
        {
            tokens.Add(current.ToString());
        }

        return tokens;
    }

    /// <summary>
    /// Java's text.split(regex): split at every match of the regular expression; trailing empty strings are removed
    /// (a leading empty string stays, except when a zero-width match is at the very start).
    /// </summary>
    public static string[] Split(string text, string regex)
    {
        if (text.Length == 0)
        {
            return [string.Empty];
        }

        var parts = Regex.Split(text, regex, RegexOptions.None, RegexTimeout).ToList();
        if (parts.Count > 1 && parts[0].Length == 0 && Regex.Match(text, regex, RegexOptions.None, RegexTimeout) is { Success: true, Index: 0, Length: 0 })
        {
            parts.RemoveAt(0);
        }

        while (parts.Count > 0 && parts[^1].Length == 0)
        {
            parts.RemoveAt(parts.Count - 1);
        }

        return parts.ToArray();
    }

    /// <summary>Java's text.replaceAll(regex, replacement): $n and ${name} are groups, \x is the character x.</summary>
    public static string ReplaceAll(string text, string regex, string replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        return Regex.Replace(text, regex, DotNetReplacement(replacement), RegexOptions.None, RegexTimeout);
    }

    /// <summary>Java's text.replaceFirst(regex, replacement), with Java's replacement rules.</summary>
    public static string ReplaceFirst(string text, string regex, string replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        return new Regex(regex, RegexOptions.None, RegexTimeout).Replace(text, DotNetReplacement(replacement), 1);
    }

    // Java's replacement text → .NET's: \x → x (a $ written as $$), $n / ${name} kept, any other $ refused as Java does
    private static string DotNetReplacement(string java)
    {
        var builder = new StringBuilder(java.Length);
        for (var i = 0; i < java.Length; i++)
        {
            var c = java[i];
            if (c == '\\')
            {
                if (++i >= java.Length)
                {
                    throw new ArgumentException("character to be escaped is missing");
                }

                builder.Append(java[i] == '$' ? "$$" : java[i].ToString());
            }
            else if (c == '$')
            {
                if (i + 1 >= java.Length || !(char.IsDigit(java[i + 1]) || java[i + 1] == '{'))
                {
                    throw new ArgumentException("Illegal group reference");
                }

                builder.Append('$');
            }
            else
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    private static readonly string[] MonthNames = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];
    private static readonly string[] DayNames = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];

    /// <summary>
    /// Java's SimpleDateFormat (English), as CPI's ${date:now:<pattern>} writes the time — .NET's format letters differ
    /// (Java "Z" is +0000, "X" is Z or +05, "S" is milliseconds, "MM" is always the month). The time is written in its
    /// own offset (CPI's runtime runs in UTC: pass DateTimeOffset.UtcNow).
    /// </summary>
    public static string FormatDate(DateTimeOffset time, string pattern)
    {
        var builder = new StringBuilder();
        for (var i = 0; i < pattern.Length;)
        {
            var c = pattern[i];
            if (c == '\'')
            {
                // 'text' is literal; '' is one quote
                if (i + 1 < pattern.Length && pattern[i + 1] == '\'')
                {
                    builder.Append('\'');
                    i += 2;
                    continue;
                }

                var end = i + 1;
                while (end < pattern.Length)
                {
                    if (pattern[end] == '\'' && end + 1 < pattern.Length && pattern[end + 1] == '\'')
                    {
                        builder.Append('\'');
                        end += 2;
                        continue;
                    }

                    if (pattern[end] == '\'')
                    {
                        break;
                    }

                    builder.Append(pattern[end]);
                    end++;
                }

                i = end + 1;
                continue;
            }

            if (!char.IsAsciiLetter(c))
            {
                builder.Append(c);
                i++;
                continue;
            }

            var n = 1;
            while (i + n < pattern.Length && pattern[i + n] == c)
            {
                n++;
            }

            builder.Append(Field(time, c, n));
            i += n;
        }

        return builder.ToString();
    }

    private static string Field(DateTimeOffset t, char letter, int n)
    {
        static string Num(long value, int width) => value.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(width, '0');
        var offset = t.Offset;
        var sign = offset < TimeSpan.Zero ? "-" : "+";
        var abs = offset.Duration();
        return letter switch
        {
            'G' => t.Year > 0 ? "AD" : "BC",
            'y' => n == 2 ? Num(t.Year % 100, 2) : Num(t.Year, n),
            'u' => Num(((int)t.DayOfWeek + 6) % 7 + 1, n),
            'M' or 'L' => n >= 4 ? MonthNames[t.Month - 1] : n == 3 ? MonthNames[t.Month - 1][..3] : Num(t.Month, n),
            'd' => Num(t.Day, n),
            'D' => Num(t.DayOfYear, n),
            'F' => Num((t.Day + 6) / 7, n),
            'E' => n >= 4 ? DayNames[(int)t.DayOfWeek] : DayNames[(int)t.DayOfWeek][..3],
            'a' => t.Hour < 12 ? "AM" : "PM",
            'H' => Num(t.Hour, n),
            'k' => Num(t.Hour == 0 ? 24 : t.Hour, n),
            'K' => Num(t.Hour % 12, n),
            'h' => Num(t.Hour % 12 == 0 ? 12 : t.Hour % 12, n),
            'm' => Num(t.Minute, n),
            's' => Num(t.Second, n),
            'S' => Num(t.Millisecond, n),
            'z' => offset == TimeSpan.Zero ? (n >= 4 ? "Coordinated Universal Time" : "UTC") : $"GMT{sign}{abs:hh\\:mm}",
            'Z' => $"{sign}{abs:hhmm}",
            'X' => offset == TimeSpan.Zero ? "Z" : n == 1 ? $"{sign}{abs:hh}" : n == 2 ? $"{sign}{abs:hhmm}" : $"{sign}{abs:hh\\:mm}",
            // Week-based letters follow Java's locale week rules: not guessed
            'w' or 'W' or 'Y' => throw new NotSupportedException($"The Java date letter '{letter}' (week based) is not supported here"),
            _ => throw new FormatException($"Illegal pattern character '{letter}'")
        };
    }

    /// <summary>
    /// Java's SimpleDateFormat.parse (English, lenient, in UTC as CPI's runtime): numbers that abut take exactly their
    /// letter count, the last one all its digits; text after the pattern is ignored; fields the pattern lacks are those
    /// of 1970-01-01T00:00:00.000Z; values out of range roll over (month 13 is January of the next year); "S" counts
    /// milliseconds; "X" / "Z" read an offset. A text that does not fit throws a FormatException (Java's ParseException).
    /// </summary>
    public static DateTimeOffset ParseDate(string text, string pattern)
    {
        var items = new List<(char Letter, int Count, string? Literal)>();
        for (var i = 0; i < pattern.Length;)
        {
            var c = pattern[i];
            if (c == '\'')
            {
                var literal = new StringBuilder();
                var j = i + 1;
                if (j < pattern.Length && pattern[j] == '\'')
                {
                    items.Add(('\0', 0, "'"));
                    i += 2;
                    continue;
                }

                while (j < pattern.Length)
                {
                    if (pattern[j] == '\'' && j + 1 < pattern.Length && pattern[j + 1] == '\'')
                    {
                        literal.Append('\'');
                        j += 2;
                        continue;
                    }

                    if (pattern[j] == '\'')
                    {
                        break;
                    }

                    literal.Append(pattern[j++]);
                }

                items.Add(('\0', 0, literal.ToString()));
                i = j + 1;
                continue;
            }

            if (!char.IsAsciiLetter(c))
            {
                items.Add(('\0', 0, c.ToString()));
                i++;
                continue;
            }

            var n = 1;
            while (i + n < pattern.Length && pattern[i + n] == c)
            {
                n++;
            }

            items.Add((c, n, null));
            i += n;
        }

        static bool Numeric(char letter, int count) => letter is 'y' or 'd' or 'D' or 'H' or 'h' or 'k' or 'K' or 'm' or 's' or 'S' or 'u' or 'F' || (letter is 'M' or 'L' && count <= 2);
        long year = 1970, month = 1, day = 1, hour = 0, minute = 0, second = 0, millis = 0;
        int? hour12 = null;
        var pm = false;
        TimeSpan offset = TimeSpan.Zero;
        var pos = 0;
        for (var k = 0; k < items.Count; k++)
        {
            var (letter, count, literal) = items[k];
            if (literal is not null)
            {
                if (string.CompareOrdinal(text, pos, literal, 0, literal.Length) != 0)
                {
                    throw new FormatException($"Unparseable date: \"{text}\"");
                }

                pos += literal.Length;
                continue;
            }

            if (Numeric(letter, count))
            {
                var abutting = k + 1 < items.Count && items[k + 1].Literal is null && Numeric(items[k + 1].Letter, items[k + 1].Count);
                var start = pos;
                var negative = false;
                if (pos < text.Length && (text[pos] == '-' || text[pos] == '+') && !abutting)
                {
                    negative = text[pos] == '-';
                    pos++;
                }

                var digitsStart = pos;
                while (pos < text.Length && char.IsAsciiDigit(text[pos]) && (!abutting || pos - digitsStart < count))
                {
                    pos++;
                }

                if (pos == digitsStart)
                {
                    throw new FormatException($"Unparseable date: \"{text}\"");
                }

                var digits = text[digitsStart..pos];
                var value = long.Parse(digits, System.Globalization.CultureInfo.InvariantCulture) * (negative ? -1 : 1);
                switch (letter)
                {
                    case 'y':
                        // Two digits for "yy": the year within 80 years before and 20 after now (Java's default century)
                        if (count <= 2 && digits.Length == 2 && !negative)
                        {
                            var now = DateTime.UtcNow.Year;
                            var candidate = now / 100 * 100 + value;
                            if (candidate > now + 20)
                            {
                                candidate -= 100;
                            }
                            else if (candidate <= now - 80)
                            {
                                candidate += 100;
                            }

                            value = candidate;
                        }

                        year = value;
                        break;
                    case 'M':
                    case 'L':
                        month = value;
                        break;
                    case 'd':
                        day = value;
                        break;
                    case 'H':
                        hour = value;
                        break;
                    case 'k':
                        hour = value == 24 ? 0 : value;
                        break;
                    case 'K':
                        hour12 = (int)value;
                        break;
                    case 'h':
                        hour12 = value == 12 ? 0 : (int)value;
                        break;
                    case 'm':
                        minute = value;
                        break;
                    case 's':
                        second = value;
                        break;
                    case 'S':
                        millis = value;
                        break;
                    default:
                        throw new NotSupportedException($"The Java date letter '{letter}' is not supported when parsing");
                }

                _ = start;
                continue;
            }

            switch (letter)
            {
                case 'M':
                case 'L':
                    {
                        var index = Array.FindIndex(MonthNames, m => text.Length - pos >= (count >= 4 ? m.Length : 3) && string.Compare(text, pos, m, 0, count >= 4 ? m.Length : 3, StringComparison.OrdinalIgnoreCase) == 0);
                        if (index < 0)
                        {
                            throw new FormatException($"Unparseable date: \"{text}\"");
                        }

                        month = index + 1;
                        pos += count >= 4 ? MonthNames[index].Length : 3;
                        break;
                    }

                case 'E':
                    {
                        var index = Array.FindIndex(DayNames, d => text.Length - pos >= (count >= 4 ? d.Length : 3) && string.Compare(text, pos, d, 0, count >= 4 ? d.Length : 3, StringComparison.OrdinalIgnoreCase) == 0);
                        if (index < 0)
                        {
                            throw new FormatException($"Unparseable date: \"{text}\"");
                        }

                        pos += count >= 4 ? DayNames[index].Length : 3;
                        break;
                    }

                case 'a':
                    if (text.Length - pos >= 2 && string.Compare(text, pos, "PM", 0, 2, StringComparison.OrdinalIgnoreCase) == 0)
                    {
                        pm = true;
                    }
                    else if (!(text.Length - pos >= 2 && string.Compare(text, pos, "AM", 0, 2, StringComparison.OrdinalIgnoreCase) == 0))
                    {
                        throw new FormatException($"Unparseable date: \"{text}\"");
                    }

                    pos += 2;
                    break;
                case 'X':
                case 'Z':
                    {
                        if (pos < text.Length && text[pos] == 'Z' && letter == 'X')
                        {
                            pos++;
                            break;
                        }

                        // Java: X = ±hh, XX = ±hhmm, XXX = ±hh:mm; Z = ±hhmm (RFC 822)
                        var shape = letter == 'Z' ? @"^([+-])(\d{2})(\d{2})" : count == 1 ? @"^([+-])(\d{2})()" : count == 2 ? @"^([+-])(\d{2})(\d{2})" : @"^([+-])(\d{2}):(\d{2})";
                        var match = System.Text.RegularExpressions.Regex.Match(text[pos..], shape, System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(1));
                        if (!match.Success)
                        {
                            throw new FormatException($"Unparseable date: \"{text}\"");
                        }

                        offset = new TimeSpan(int.Parse(match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture), match.Groups[3].Value.Length > 0 ? int.Parse(match.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture) : 0, 0);
                        if (match.Groups[1].Value == "-")
                        {
                            offset = -offset;
                        }

                        pos += match.Length;
                        break;
                    }

                default:
                    throw new NotSupportedException($"The Java date letter '{letter}' is not supported when parsing");
            }
        }

        if (hour12 is { } h12)
        {
            hour = h12 + (pm ? 12 : 0);
        }
        else if (pm && hour < 12)
        {
            hour += 12;
        }

        // Lenient: every field may roll over into the next
        var local = new DateTime(1, 1, 1, 0, 0, 0, DateTimeKind.Unspecified)
            .AddYears((int)(year - 1)).AddMonths((int)(month - 1)).AddDays(day - 1)
            .AddHours(hour).AddMinutes(minute).AddSeconds(second).AddMilliseconds(millis);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }

    /// <summary>
    /// Java's Double.toString(d) (also a Groovy double in a string, POI's numeric cell text): NaN, Infinity, -Infinity;
    /// 0.0 / -0.0; from 0.001 up to 10^7 plain decimal with at least one fraction digit ("100.0", "12.5"); otherwise
    /// scientific "d.dddE±n" ("1.0E7", "1.2345678E7", "2.5E-7"). The digits as Java (JDK 8 to 18, which CPI runs) gives
    /// them, checked against JDK 17 on 200,000 values: every value with up to 15 significant digits (amounts, cents,
    /// thousandths, scaled values, the 0.001 and 10^7 edges) is exactly Java's. Known to differ in the last digits: whole
    /// numbers of 2^53 (about 9×10^15) and more, and a few values beyond 10^22 or below 10^-307, where old Java prints
    /// more digits than needed (9.999999999999999E22 for 1.0E23, 4.9E-324) — Java's own algorithm is not copied here.
    /// </summary>
    public static string DoubleToString(double value)
    {
        if (double.IsNaN(value)) return "NaN";
        if (double.IsPositiveInfinity(value)) return "Infinity";
        if (double.IsNegativeInfinity(value)) return "-Infinity";
        if (value == 0) return double.IsNegative(value) ? "-0.0" : "0.0";
        // The digits: a value that is a whole number below 2^63 is printed with its exact digits (as Java up to JDK 18
        // does: 1.99719387414532448E17); any other value with the shortest digits that read back as the same double
        // (.NET's "R"). |value| = 0.d1d2… × 10^exponent
        var text = Math.Abs(value) < 9.2233720368547758E18 && Math.Abs(value) == Math.Floor(Math.Abs(value))
            ? ((long)Math.Abs(value)).ToString(CultureInfo.InvariantCulture)
            : Math.Abs(value).ToString("R", CultureInfo.InvariantCulture);
        string digits;
        int exponent;
        var e = text.IndexOf('E');
        if (e >= 0)
        {
            digits = text[..e].Replace(".", string.Empty, StringComparison.Ordinal);
            exponent = int.Parse(text[(e + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture) + 1;
        }
        else
        {
            var point = text.IndexOf('.');
            var whole = point < 0 ? text : text[..point];
            var fraction = point < 0 ? string.Empty : text[(point + 1)..];
            if (whole.TrimStart('0').Length > 0)
            {
                exponent = whole.TrimStart('0').Length;
                digits = whole.TrimStart('0') + fraction;
            }
            else
            {
                exponent = -(fraction.Length - fraction.TrimStart('0').Length);
                digits = fraction.TrimStart('0');
            }
        }

        digits = digits.TrimEnd('0');
        if (digits.Length == 0) digits = "0";
        var sign = value < 0 ? "-" : string.Empty;
        var magnitude = Math.Abs(value);
        if (magnitude >= 1e-3 && magnitude < 1e7)
        {
            if (exponent > 0)
            {
                var integer = exponent >= digits.Length ? digits + new string('0', exponent - digits.Length) : digits[..exponent];
                var fraction = exponent >= digits.Length ? "0" : digits[exponent..];
                return $"{sign}{integer}.{fraction}";
            }

            return $"{sign}0.{new string('0', -exponent)}{digits}";
        }

        return $"{sign}{digits[0]}.{(digits.Length > 1 ? digits[1..] : "0")}E{(exponent - 1).ToString(CultureInfo.InvariantCulture)}";
    }
}
