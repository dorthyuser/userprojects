using System.Collections;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace CustomerLookupFromS4HANAFunction;

/// <summary>
/// Groovy's JSON, character for character, as CPI's scripts write and read it (groovy.json of Groovy 2.4.21 — script
/// steps 1.x — and 4.0.29 — steps 2.0: the same in both, checked against both):
///   ToJson(value)        JsonOutput.toJson(value) and JsonBuilder.toString(): no spaces; maps in their order; every
///                        character below space, above '~', and " \ written escaped (\u00e9, lower-case hex); numbers
///                        as Java writes them (1.0, 1.0E7; a decimal as BigDecimal: 1.50, 1E-7); dates as
///                        yyyy-MM-dd'T'HH:mm:ss+0000 in GMT
///   PrettyPrint(json)    JsonOutput.prettyPrint: 4-space indent, "key": value, numbers as written, {} as {\n    \n}
///   ToPrettyJson(value)  JsonBuilder.toPrettyString()
///   Parse(text)          new JsonSlurper().parseText(text): an object an OrderedDictionary&lt;string, object?&gt; in the
///                        order read (a repeated key keeps its first place and its last value — CPI keeps this order
///                        on Java 21 too since its fix in patches 8.47.22 / 7.56.19 / 6.83.98), an array a
///                        List&lt;object?&gt;, a whole number an int — up to 10 characters, as Groovy decides — else a long
///                        (beyond long it wraps, as Groovy's does), any other number a JavaBigDecimal (exact: 1.50,
///                        1E+2), true / false, null, a string
///   Text(value)          Groovy's "${value}" of such a value (and its toString(), but a map's own toString() is
///                        Java's {a=1}): true / false, null, 1.50, 1E+2; a map [a:1, b:[1, x]], [:] when empty
/// Build what a script builds as the same values: a Groovy map [a: 1] or a JsonBuilder closure is an
/// OrderedDictionary&lt;string, object?&gt; in the order written (map["a"] = 1: a repeated key keeps its first place);
/// a list a List&lt;object?&gt;. A float, a DateTime of no time zone, or an object other than these, is refused: Groovy
/// would write other text for it. Added by the build: never write or change it.
/// </summary>
public static class CpiJson
{
    /// <summary>JsonOutput.toJson(value) / JsonBuilder.toString().</summary>
    public static string ToJson(object? value)
    {
        var builder = new StringBuilder();
        Write(value, builder);
        return builder.ToString();
    }

    /// <summary>JsonBuilder.toPrettyString().</summary>
    public static string ToPrettyJson(object? value) => PrettyPrint(ToJson(value));

    /// <summary>JsonOutput.unescaped(text): written as it is.</summary>
    public static Unescaped Raw(string text) => new(text);

    /// <summary>JsonOutput.prettyPrint(json).</summary>
    public static string PrettyPrint(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        var output = new StringBuilder(json.Length * 6 / 5);
        var indent = 0;
        var lexer = new Reader(json);
        while (lexer.NextToken(out var kind, out var text))
        {
            switch (kind)
            {
                case '{':
                case '[':
                    indent += 4;
                    output.Append(kind).Append('\n').Append(' ', indent);
                    break;
                case '}':
                case ']':
                    indent -= 4;
                    output.Append('\n');
                    if (indent > 0)
                    {
                        output.Append(' ', indent);
                    }

                    output.Append(kind);
                    break;
                case ',':
                    output.Append(",\n").Append(' ', Math.Max(indent, 0));
                    break;
                case ':':
                    output.Append(": ");
                    break;
                case '"':
                    WriteString(text, output);
                    break;
                default:
                    output.Append(text);
                    break;
            }
        }

        return output.ToString();
    }

    /// <summary>new JsonSlurper().parseText(text).</summary>
    public static object? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new Reader(text).ReadValue();
    }

    /// <summary>Groovy's "${value}" (InvokerHelper.toString) of a value as Parse gives it or a script builds it.</summary>
    public static string Text(object? value)
    {
        var buffer = new StringBuilder();
        WriteText(value, buffer);
        return buffer.ToString();
    }

    private static void WriteText(object? value, StringBuilder buffer)
    {
        switch (value)
        {
            case null:
                buffer.Append("null");
                return;
            case string s:
                buffer.Append(s);
                return;
            case char c:
                buffer.Append(c);
                return;
            case bool b:
                buffer.Append(b ? "true" : "false");
                return;
            case int or long or short or sbyte or byte or ushort or uint or ulong or BigInteger:
                buffer.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                return;
            case double d:
                buffer.Append(JavaCompat.DoubleToString(d));
                return;
            case decimal m:
                buffer.Append(JavaBigDecimal.FromDecimal(m).ToString());
                return;
            case JavaBigDecimal j:
                buffer.Append(j.ToString());
                return;
            case IDictionary<string, object?> or IDictionary:
                var entries = Entries(value);
                if (entries.Count == 0)
                {
                    buffer.Append("[:]");
                    return;
                }

                buffer.Append('[');
                var firstEntry = true;
                foreach (var (key, item) in entries)
                {
                    if (!firstEntry)
                    {
                        buffer.Append(", ");
                    }

                    firstEntry = false;
                    buffer.Append(key).Append(':');
                    WriteText(item, buffer);
                }

                buffer.Append(']');
                return;
            case IList list:
                buffer.Append('[');
                for (var i = 0; i < list.Count; i++)
                {
                    if (i > 0)
                    {
                        buffer.Append(", ");
                    }

                    WriteText(list[i], buffer);
                }

                buffer.Append(']');
                return;
            default:
                throw new NotSupportedException($"A {value.GetType().Name} value: Groovy's text for it is not reproduced — give a string, number, bool, map or list");
        }
    }

    private static void Write(object? value, StringBuilder buffer)
    {
        switch (value)
        {
            case null:
                buffer.Append("null");
                return;
            case string s:
                WriteString(s, buffer);
                return;
            case char c:
                WriteString(c.ToString(), buffer);
                return;
            case bool b:
                buffer.Append(b ? "true" : "false");
                return;
            case int or long or short or sbyte or byte or ushort or uint or ulong or BigInteger:
                buffer.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                return;
            case double d:
                if (double.IsNaN(d))
                {
                    throw new InvalidOperationException("Number NaN can't be serialized as JSON: NaN are not allowed in JSON.");
                }

                if (double.IsInfinity(d))
                {
                    throw new InvalidOperationException($"Number {(d > 0 ? "Infinity" : "-Infinity")} can't be serialized as JSON: infinite are not allowed in JSON.");
                }

                buffer.Append(JavaCompat.DoubleToString(d));
                return;
            case float:
                throw new NotSupportedException("A float value: Java's Float.toString is not reproduced — use double or decimal, as the script's Groovy number is");
            case decimal m:
                buffer.Append(JavaBigDecimal.FromDecimal(m).ToString());
                return;
            case JavaBigDecimal j:
                buffer.Append(j.ToString());
                return;
            case DateTimeOffset t:
                WriteString(t.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) + "+0000", buffer);
                return;
            case DateTime t:
                if (t.Kind == DateTimeKind.Unspecified)
                {
                    throw new NotSupportedException("A DateTime of no time zone: a Java Date is an instant — give a DateTimeOffset or a UTC DateTime");
                }

                WriteString(t.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture) + "+0000", buffer);
                return;
            case Unescaped u:
                buffer.Append(u.Text);
                return;
            case byte[]:
                throw new NotSupportedException("A byte array: Java's bytes are signed (-128..127), so Groovy writes other numbers — give the numbers the script writes");
            case IDictionary<string, object?> or IDictionary:
                WriteMap(Entries(value), buffer);
                return;
            case IEnumerable items:
                buffer.Append('[');
                var first = true;
                foreach (var item in items)
                {
                    if (!first)
                    {
                        buffer.Append(',');
                    }

                    first = false;
                    Write(item, buffer);
                }

                buffer.Append(']');
                return;
            default:
                throw new NotSupportedException($"A {value.GetType().Name} value: Groovy would write its properties — build an OrderedDictionary<string, object?> of what the script writes");
        }
    }

    // A map's entries in its order (a non-generic dictionary's keys as their text)
    private static List<(string Key, object? Value)> Entries(object map) => map is IDictionary<string, object?> typed
        ? typed.Select(p => (p.Key, p.Value)).ToList()
        : ((IDictionary)map).Cast<DictionaryEntry>().Select(p => (p.Key.ToString() ?? string.Empty, p.Value)).ToList();

    private static void WriteMap(List<(string Key, object? Value)> entries, StringBuilder buffer)
    {
        buffer.Append('{');
        var first = true;
        foreach (var (key, value) in entries)
        {
            if (!first)
            {
                buffer.Append(',');
            }

            first = false;
            WriteString(key, buffer);
            buffer.Append(':');
            Write(value, buffer);
        }

        buffer.Append('}');
    }

    // Groovy's CharBuf.addJsonEscapedString: " \ \b \f \n \r \t by name, every other character below space or above '~'
    // as \u with lower-case hex; '/' as it is
    private static void WriteString(string text, StringBuilder buffer)
    {
        buffer.Append('"');
        foreach (var c in text)
        {
            switch (c)
            {
                case '"':
                    buffer.Append("\\\"");
                    break;
                case '\\':
                    buffer.Append("\\\\");
                    break;
                case '\b':
                    buffer.Append("\\b");
                    break;
                case '\f':
                    buffer.Append("\\f");
                    break;
                case '\n':
                    buffer.Append("\\n");
                    break;
                case '\r':
                    buffer.Append("\\r");
                    break;
                case '\t':
                    buffer.Append("\\t");
                    break;
                default:
                    if (c < ' ' || c > '~')
                    {
                        buffer.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        buffer.Append(c);
                    }

                    break;
            }
        }

        buffer.Append('"');
    }

    /// <summary>JsonOutput.unescaped: text written into the JSON as it is.</summary>
    public sealed record Unescaped(string Text);

    // The JSON reader of Parse and the tokenizer of PrettyPrint (Groovy's JsonSlurper / JsonLexer rules)
    private sealed class Reader(string text)
    {
        private int _at;

        public object? ReadValue()
        {
            SkipSpace();
            if (_at >= text.Length)
            {
                throw Error("the text ends before a value");
            }

            var c = text[_at];
            switch (c)
            {
                case '{':
                    return ReadObject();
                case '[':
                    return ReadArray();
                case '"':
                    return ReadString();
                case 't':
                    return ReadWord("true", true);
                case 'f':
                    return ReadWord("false", false);
                case 'n':
                    return ReadWord("null", null);
                default:
                    if (c == '-' || char.IsAsciiDigit(c))
                    {
                        return NumberValue(ReadNumberText());
                    }

                    throw Error($"Unable to determine the current character, it is not a string, number, array, or object The current character read is '{c}'");
            }
        }

        // PrettyPrint's tokens: { } [ ] , : a string (decoded) or a literal (number, true, false, null) as written
        public bool NextToken(out char kind, out string value)
        {
            SkipSpace();
            value = string.Empty;
            kind = '\0';
            if (_at >= text.Length)
            {
                return false;
            }

            var c = text[_at];
            if (c is '{' or '}' or '[' or ']' or ',' or ':')
            {
                _at++;
                kind = c;
                return true;
            }

            if (c == '"')
            {
                kind = '"';
                value = ReadString();
                return true;
            }

            if (c == '-' || char.IsAsciiDigit(c))
            {
                kind = '0';
                value = ReadNumberText();
                return true;
            }

            foreach (var word in new[] { "true", "false", "null" })
            {
                if (string.CompareOrdinal(text, _at, word, 0, word.Length) == 0)
                {
                    _at += word.Length;
                    kind = 'w';
                    value = word;
                    return true;
                }
            }

            throw Error($"Unable to determine the current character, it is not a string, number, array, or object The current character read is '{c}'");
        }

        private OrderedDictionary<string, object?> ReadObject()
        {
            var map = new OrderedDictionary<string, object?>();
            _at++;
            SkipSpace();
            if (Peek() == '}')
            {
                _at++;
                return map;
            }

            while (true)
            {
                SkipSpace();
                if (Peek() != '"')
                {
                    throw Error("an object's key must be a string");
                }

                var key = ReadString();
                SkipSpace();
                if (Peek() != ':')
                {
                    throw Error("':' expected after an object's key");
                }

                _at++;
                map[key] = ReadValue();
                SkipSpace();
                var next = Peek();
                _at++;
                if (next == '}')
                {
                    return map;
                }

                if (next != ',')
                {
                    throw Error("',' or '}' expected in an object");
                }
            }
        }

        private List<object?> ReadArray()
        {
            var list = new List<object?>();
            _at++;
            SkipSpace();
            if (Peek() == ']')
            {
                _at++;
                return list;
            }

            while (true)
            {
                list.Add(ReadValue());
                SkipSpace();
                var next = Peek();
                _at++;
                if (next == ']')
                {
                    return list;
                }

                if (next != ',')
                {
                    throw Error("',' or ']' expected in an array");
                }
            }
        }

        private string ReadString()
        {
            var builder = new StringBuilder();
            _at++;
            while (true)
            {
                if (_at >= text.Length)
                {
                    throw Error("a string is not closed");
                }

                var c = text[_at++];
                if (c == '"')
                {
                    return builder.ToString();
                }

                if (c != '\\')
                {
                    builder.Append(c);
                    continue;
                }

                if (_at >= text.Length)
                {
                    throw Error("a string is not closed");
                }

                var e = text[_at++];
                switch (e)
                {
                    case '"':
                    case '\\':
                    case '/':
                        builder.Append(e);
                        break;
                    case 'b':
                        builder.Append('\b');
                        break;
                    case 'f':
                        builder.Append('\f');
                        break;
                    case 'n':
                        builder.Append('\n');
                        break;
                    case 'r':
                        builder.Append('\r');
                        break;
                    case 't':
                        builder.Append('\t');
                        break;
                    case 'u':
                        if (_at + 4 > text.Length || !int.TryParse(text.AsSpan(_at, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code))
                        {
                            throw Error("a \\u escape needs four hex digits");
                        }

                        builder.Append((char)code);
                        _at += 4;
                        break;
                    default:
                        throw Error($"unknown escape \\{e}");
                }
            }
        }

        private string ReadNumberText()
        {
            var start = _at;
            if (Peek() == '-')
            {
                _at++;
            }

            while (_at < text.Length && (char.IsAsciiDigit(text[_at]) || text[_at] is '.' or 'e' or 'E' or '+' or '-'))
            {
                _at++;
            }

            return text[start.._at];
        }

        private object? ReadWord(string word, object? value)
        {
            if (string.CompareOrdinal(text, _at, word, 0, word.Length) != 0)
            {
                throw Error($"Unable to determine the current character, it is not a string, number, array, or object The current character read is '{text[_at]}'");
            }

            _at += word.Length;
            return value;
        }

        // Groovy's JsonSlurper: a whole number is an int when it fits, else a long (wrapping past long, as Groovy's
        // does); a number with '.', 'e' or 'E' a BigDecimal of exactly that text
        private object NumberValue(string number)
        {
            if (number.IndexOfAny(['.', 'e', 'E']) >= 0)
            {
                return JavaBigDecimal.Parse(number);
            }

            if (!BigInteger.TryParse(number, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var whole))
            {
                throw Error($"'{number}' is not a number");
            }

            // Groovy decides by the text, as written: up to "2147483647" ("-2147483648") in length and order an int
            var limit = number[0] == '-' ? "-2147483648" : "2147483647";
            var fitsInt = number.Length < limit.Length || (number.Length == limit.Length && string.CompareOrdinal(number, limit) <= 0);
            return fitsInt ? (object)(int)whole : unchecked((long)(ulong)(whole & ulong.MaxValue));
        }

        private char Peek() => _at < text.Length ? text[_at] : '\0';

        private void SkipSpace()
        {
            while (_at < text.Length && text[_at] <= ' ')
            {
                _at++;
            }
        }

        private FormatException Error(string message) => new($"{message} (at character {_at} of the JSON)");
    }
}

/// <summary>
/// Java's BigDecimal as Groovy holds a decimal number (a JSON number with '.', 'e' or 'E'; a Groovy literal like 1.50):
/// its digits and scale exactly, written as Java's toString writes them (1.50, 1E+2, 0.01, 1E-7).
/// </summary>
public readonly record struct JavaBigDecimal(BigInteger Unscaled, int Scale)
{
    /// <summary>new BigDecimal(text): an optional sign, digits with an optional '.', an optional exponent.</summary>
    public static JavaBigDecimal Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var s = text;
        var exponent = 0;
        var e = s.IndexOfAny(['e', 'E']);
        if (e >= 0)
        {
            exponent = int.Parse(s[(e + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            s = s[..e];
        }

        var negative = s.StartsWith('-');
        if (s.StartsWith('-') || s.StartsWith('+'))
        {
            s = s[1..];
        }

        var point = s.IndexOf('.', StringComparison.Ordinal);
        var digits = point < 0 ? s : s[..point] + s[(point + 1)..];
        if (digits.Length == 0 || !digits.All(char.IsAsciiDigit))
        {
            throw new FormatException($"'{text}' is not a number");
        }

        var fraction = point < 0 ? 0 : s.Length - point - 1;
        var unscaled = BigInteger.Parse(digits, CultureInfo.InvariantCulture);
        return new JavaBigDecimal(negative ? -unscaled : unscaled, checked(fraction - exponent));
    }

    /// <summary>A .NET decimal as the BigDecimal of the same digits and scale.</summary>
    public static JavaBigDecimal FromDecimal(decimal value)
    {
        var bits = decimal.GetBits(value);
        var unscaled = (new BigInteger((uint)bits[2]) << 64) | (new BigInteger((uint)bits[1]) << 32) | new BigInteger((uint)bits[0]);
        return new JavaBigDecimal(bits[3] < 0 ? -unscaled : unscaled, (bits[3] >> 16) & 0xFF);
    }

    /// <summary>The value as a .NET decimal (OverflowException beyond decimal's range or 28 places).</summary>
    public decimal ToDecimal() => decimal.Parse(ToString(), NumberStyles.Float, CultureInfo.InvariantCulture);

    /// <summary>The value as a double (Java's doubleValue()).</summary>
    public double ToDouble() => double.Parse(ToString(), NumberStyles.Float, CultureInfo.InvariantCulture);

    /// <summary>Java's BigDecimal.toString().</summary>
    public override string ToString()
    {
        var coefficient = BigInteger.Abs(Unscaled).ToString(CultureInfo.InvariantCulture);
        var sign = Unscaled.Sign < 0 ? "-" : string.Empty;
        var adjusted = -(long)Scale + (coefficient.Length - 1);
        if (Scale == 0)
        {
            return sign + coefficient;
        }

        if (Scale > 0 && adjusted >= -6)
        {
            return coefficient.Length > Scale
                ? sign + coefficient[..^Scale] + "." + coefficient[^Scale..]
                : sign + "0." + new string('0', Scale - coefficient.Length) + coefficient;
        }

        var mantissa = coefficient.Length > 1 ? coefficient[0] + "." + coefficient[1..] : coefficient;
        return sign + mantissa + "E" + (adjusted >= 0 ? "+" : "-") + Math.Abs(adjusted).ToString(CultureInfo.InvariantCulture);
    }
}
