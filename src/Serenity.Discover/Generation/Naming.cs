using System.Text;

namespace Serenity.Discover.Generation;

/// <summary>Turns source names into C# identifiers and literals.</summary>
internal static class Naming
{
    private static readonly HashSet<string> s_keywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue",
        "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally",
        "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params", "private", "protected",
        "public", "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string",
        "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
        "using", "virtual", "void", "volatile", "while",
    };

    /// <summary>
    /// <c>"Lumină bucătărie"</c> → <c>LuminaBucatarie</c>, <c>brightness_pct</c> → <c>BrightnessPct</c>,
    /// <c>2nd floor</c> → <c>_2ndFloor</c>. Diacritics are stripped; anything not a letter or digit separates words.
    /// </summary>
    public static string Pascal(string text)
    {
        StringBuilder result = new();
        bool startOfWord = true;

        foreach (char c in StripDiacritics(text))
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                result.Append(startOfWord ? char.ToUpperInvariant(c) : c);
                startOfWord = false;
            }
            else
            {
                startOfWord = true;
            }
        }

        if (result.Length == 0)
        {
            return "_";
        }

        return char.IsAsciiDigit(result[0]) ? "_" + result : result.ToString();
    }

    /// <summary>A parameter name: <c>BrightnessPct</c> → <c>brightnessPct</c>, keywords escaped (<c>@default</c>).</summary>
    public static string Camel(string pascal)
    {
        string camel = pascal.StartsWith('_') ? pascal : char.ToLowerInvariant(pascal[0]) + pascal[1..];
        return s_keywords.Contains(camel) ? "@" + camel : camel;
    }

    /// <summary>
    /// Removes a leading <paramref name="prefix"/> repeated from the parent (<c>Fridge Plug Power</c> under <c>Fridge Plug</c>
    /// → <c>Power</c>). Matches whole words, ignoring case and diacritics; returns <paramref name="name"/> when nothing would remain.
    /// </summary>
    public static string StripPrefix(string name, string prefix)
    {
        string plainName = StripDiacritics(name);
        string plainPrefix = StripDiacritics(prefix).Trim();

        if (plainPrefix.Length == 0
            || plainName.Length <= plainPrefix.Length
            || !plainName.StartsWith(plainPrefix, StringComparison.OrdinalIgnoreCase)
            || char.IsAsciiLetterOrDigit(plainName[plainPrefix.Length]))
        {
            return name;
        }

        string rest = name[plainPrefix.Length..].TrimStart(' ', '-', '_', '.', ':');
        return rest.Length == 0 ? name : rest;
    }

    /// <summary>Whether two names are the same, ignoring case, diacritics and punctuation.</summary>
    public static bool SameName(string a, string b) => string.Equals(Pascal(a), Pascal(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>A simple English plural for group names: <c>Person</c> → <c>Persons</c>, <c>Switch</c> → <c>Switches</c>.</summary>
    public static string Plural(string word) =>
        word.EndsWith('s') || word.EndsWith('x') || word.EndsWith("ch", StringComparison.Ordinal) || word.EndsWith("sh", StringComparison.Ordinal)
            ? word + "es"
            : word.EndsWith('y') && word.Length > 1 && !"aeiou".Contains(word[^2], StringComparison.Ordinal)
                ? word[..^1] + "ies"
                : word + "s";

    /// <summary>A C# string literal.</summary>
    public static string Literal(string value)
    {
        StringBuilder result = new("\"");
        foreach (char c in value)
        {
            result.Append(c switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                _ when char.IsControl(c) => $"\\u{(int)c:x4}",
                _ => c.ToString(),
            });
        }

        return result.Append('"').ToString();
    }

    /// <summary>Text for an XML doc comment.</summary>
    public static string Xml(string text) =>
        text.Replace("&", "&amp;", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal);

    // A fixed table instead of Unicode normalization, which does nothing under invariant globalization.
    private static string StripDiacritics(string text)
    {
        StringBuilder result = new(text.Length);
        foreach (char c in text)
        {
            int index = Accented.IndexOf(c, StringComparison.Ordinal);
            if (index >= 0)
            {
                result.Append(Plain[index]);
            }
            else if (c is 'ß')
            {
                result.Append("ss");
            }
            else if (c is 'æ' or 'Æ' or 'œ' or 'Œ')
            {
                result.Append(c is 'æ' ? "ae" : c is 'Æ' ? "Ae" : c is 'œ' ? "oe" : "Oe");
            }
            else
            {
                result.Append(c);
            }
        }

        return result.ToString();
    }

    private const string Accented =
        "ăâîșțşţĂÂÎȘȚŞŢ" +
        "àáâãäåèéêëìíîïòóôõöøùúûüýÿñçðþ" +
        "ÀÁÂÃÄÅÈÉÊËÌÍÎÏÒÓÔÕÖØÙÚÛÜÝŸÑÇÐÞ" +
        "āăąćĉċčďđēĕėęěĝğġģĥħĩīĭįıĵķĺļľŀłńņňōŏőŕŗřśŝşšţťŧũūŭůűųŵŷźżž" +
        "ĀĂĄĆĈĊČĎĐĒĔĖĘĚĜĞĠĢĤĦĨĪĬĮİĴĶĹĻĽĿŁŃŅŇŌŎŐŔŖŘŚŜŞŠŢŤŦŨŪŬŮŰŲŴŶŹŻŽ";

    private const string Plain =
        "aaiststAAISTST" +
        "aaaaaaeeeeiiiioooooouuuuyyncdt" +
        "AAAAAAEEEEIIIIOOOOOOUUUUYYNCDT" +
        "aaaccccddeeeeegggghhiiiiijklllllnnnooorrrsssstttuuuuuuwyzzz" +
        "AAACCCCDDEEEEEGGGGHHIIIIIJKLLLLLNNNOOORRRSSSSTTTUUUUUUWYZZZ";
}
