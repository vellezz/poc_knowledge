namespace Mental.Bff.Tests.Infrastructure;

/// <summary>Katalog repozytorium (ten z <c>Materials.sln</c>) — dla testów czytających pliki źródłowe i ustawienia.</summary>
public static class Repository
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

    public static string Project(string name) => Path.Combine(Root(), "src", "Bff", name);
}
