using System.Text;

namespace Serenity.Discover.Generation;

/// <summary>Writes indented C# source.</summary>
internal sealed class CodeWriter
{
    private readonly StringBuilder _text = new();
    private int _indent;

    /// <summary>Writes a line at the current indentation; an empty line when <paramref name="line"/> is empty.</summary>
    public CodeWriter Line(string line = "")
    {
        if (line.Length > 0)
        {
            _text.Append(' ', _indent * 4);
        }

        _text.Append(line).Append('\n');
        return this;
    }

    /// <summary>Writes <c>{</c> and indents.</summary>
    public CodeWriter Open()
    {
        Line("{");
        _indent++;
        return this;
    }

    /// <summary>Unindents and writes <c>}</c>.</summary>
    public CodeWriter Close()
    {
        _indent--;
        return Line("}");
    }

    /// <summary>Writes a one-line XML summary.</summary>
    public CodeWriter Summary(string text) => Line($"/// <summary>{Naming.Xml(text)}</summary>");

    public override string ToString() => _text.ToString();
}
