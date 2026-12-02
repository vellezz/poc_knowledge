namespace Materials.Tests;

internal static class Repository
{
    public static string Root()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Materials.sln")))
                return directory.FullName;
        }

        throw new InvalidOperationException("Nie znaleziono katalogu repozytorium (Materials.sln).");
    }
}
