namespace Bff.Tests;

public static class Repository
{
    public static string BffProject => typeof(Program).Assembly.GetName().Name!;

    public static string Root()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Materials.sln")))
                return directory.FullName;
        }

        throw new InvalidOperationException("Nie znaleziono katalogu repozytorium (Materials.sln).");
    }

    public static string Project() => Path.Combine(Root(), "src", "Bff", BffProject);
}
