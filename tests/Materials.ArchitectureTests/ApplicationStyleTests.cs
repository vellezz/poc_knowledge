using System.Reflection;
using System.Text.RegularExpressions;

namespace Materials.ArchitectureTests;

/// <summary>
/// Styl warstwy aplikacji katalogu według wzorca organizacji: przypadki użycia w <c>Features/{Agregat}/{PrzypadekUżycia}</c>
/// z przestrzenią nazw równą folderowi, a kod katalogu nie rozpakowuje wyników domeny (<c>Value</c>, <c>Failure</c>,
/// <c>IsSuccess</c>) — wynik metody agregatu wraca do potoku bez zmian. Biblioteka (<c>Materials.Application.Library</c>)
/// jest wyłączona do czasu T5; zachowania potoku (bloki wspólne) czytają wynik z definicji.
/// </summary>
public partial class ApplicationStyleTests
{
    private static Assembly Application => typeof(Materials.Application.MaterialsApplication).Assembly;

    private static readonly string[] CatalogRoots =
        ["Materials.Application.Features.", "Materials.Application.Editorial.", "Materials.Application.Validation."];

    private static readonly string[] ResultMembers = ["get_Value", "get_Failure", "get_IsSuccess"];

    [Fact]
    public void Catalog_application_code_does_not_unpack_domain_results()
        => CallSites.Of(Application)
            .Where(c => CatalogRoots.Any(root => c.Caller.StartsWith(root, StringComparison.Ordinal)))
            .Where(c => c.DeclaringNamespace == "Materials.Domain.BuildingBlocks" && c.DeclaringType is "Result" or "Result`1"
                        && ResultMembers.Contains(c.Method))
            .Select(c => $"{c.Caller} -> {c.DeclaringType}.{c.Method}")
            .Distinct()
            .Should().BeEmpty();

    [Fact]
    public void Every_application_feature_file_has_the_namespace_of_its_folder()
    {
        var features = Path.Combine(RepositoryRoot(), "src", "Services", "Materials", "Materials.Application", "Features");
        var files = Directory.EnumerateFiles(features, "*.cs", SearchOption.AllDirectories).ToList();

        files.Should().NotBeEmpty();
        files
            .Select(file => (File: Path.GetRelativePath(features, file), Expected: ExpectedNamespace(features, file), Actual: DeclaredNamespace(file)))
            .Where(f => f.Actual != f.Expected)
            .Select(f => $"{f.File}: {f.Actual} (oczekiwano {f.Expected})")
            .Should().BeEmpty();
    }

    private static string ExpectedNamespace(string features, string file)
    {
        var folder = Path.GetRelativePath(features, Path.GetDirectoryName(file)!);
        return folder == "." ? "Materials.Application.Features" : "Materials.Application.Features." + folder.Replace(Path.DirectorySeparatorChar, '.');
    }

    private static string? DeclaredNamespace(string file)
        => NamespaceLine().Match(File.ReadAllText(file)) is { Success: true } match ? match.Groups[1].Value : null;

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Materials.sln")))
            directory = directory.Parent;
        return directory?.FullName ?? throw new InvalidOperationException("Nie znaleziono katalogu repozytorium (Materials.sln).");
    }

    [GeneratedRegex(@"^namespace\s+([\w.]+)\s*;", RegexOptions.Multiline)]
    private static partial Regex NamespaceLine();
}
