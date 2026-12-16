using Serenity.Discover.Generation;

namespace Serenity.Discover;

/// <summary>Replaces the generated files in the output folder: old <c>*.g.cs</c> files are removed, the new ones written.</summary>
internal static class GeneratedFiles
{
    public static void Replace(string folder, IReadOnlyList<GeneratedFile> files)
    {
        Directory.CreateDirectory(folder);

        foreach (string old in Directory.EnumerateFiles(folder, "*.g.cs"))
        {
            File.Delete(old);
        }

        foreach (GeneratedFile file in files)
        {
            File.WriteAllText(Path.Combine(folder, file.FileName), file.Content);
        }
    }
}
