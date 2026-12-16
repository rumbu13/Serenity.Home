namespace Serenity.Discover;

/// <summary>Finds the repository root: the nearest folder, from the current one upwards, that contains <c>Serenity.slnx</c>.</summary>
internal static class RepositoryRoot
{
    public static string Find()
    {
        for (DirectoryInfo? directory = new(Environment.CurrentDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Serenity.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Run Serenity.Discover from inside the Serenity repository (Serenity.slnx not found).");
    }
}
