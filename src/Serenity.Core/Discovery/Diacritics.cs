using System.Text;

namespace Serenity.Discovery;

/// <summary>
/// Strips diacritics the same way everywhere, so providers can compare names the way the generator will name them.
/// </summary>
public static class Diacritics
{
    // A fixed table instead of Unicode normalization, which does nothing under invariant globalization.
    /// <summary>Replaces accented Latin letters with plain ones (<c>Răzvan</c> → <c>Razvan</c>, <c>ß</c> → <c>ss</c>).</summary>
    /// <param name="text">The text.</param>
    /// <returns>The text without diacritics.</returns>
    public static string Strip(string text)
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
