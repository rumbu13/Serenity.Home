using System.Text;
using Serenity.Discovery;

namespace Serenity.Description;

/// <summary>The naming rules providers use for <see cref="ThingDescription.Name"/> and member names.</summary>
public static class Names
{
    /// <summary>
    /// A PascalCase identifier from source text: diacritics stripped, apostrophes dropped, other non-alphanumerics
    /// separate words, <c>_</c> before a leading digit. <c>"Răzvan's laptop"</c> → <c>RazvansLaptop</c>.
    /// </summary>
    public static string Pascal(string text)
    {
        StringBuilder result = new();
        bool startOfWord = true;

        foreach (char c in Diacritics.Strip(text))
        {
            if (c is '\'' or '\u2019')
            {
                continue;
            }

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

    /// <summary>A camelCase identifier, for parameters.</summary>
    public static string Camel(string text)
    {
        string pascal = Pascal(text);
        return pascal.StartsWith('_') ? pascal : char.ToLowerInvariant(pascal[0]) + pascal[1..];
    }

    /// <summary>
    /// <paramref name="name"/> without a leading <paramref name="prefix"/> repeated from its parent
    /// (<c>"Fridge Plug Power"</c> under <c>"Fridge Plug"</c> → <c>"Power"</c>). Unchanged when nothing would remain.
    /// </summary>
    public static string StripPrefix(string name, string prefix)
    {
        string plainName = Diacritics.Strip(name);
        string plainPrefix = Diacritics.Strip(prefix).Trim();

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

    /// <summary>Whether two source names give the same identifier.</summary>
    public static bool Same(string a, string b) => string.Equals(Pascal(a), Pascal(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>Letters, digits and <c>_</c>, not starting with a digit.</summary>
    public static bool IsIdentifier(string name) =>
        name.Length > 0 && !char.IsAsciiDigit(name[0]) && name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');
}
