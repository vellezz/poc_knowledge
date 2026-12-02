using System.Reflection;
using System.Text.RegularExpressions;

namespace Materials.ArchitectureTests;

/// <summary>
/// Styl warstwy aplikacji według wzorca organizacji: przypadki użycia w <c>Features/{Agregat}/{PrzypadekUżycia}</c>
/// z przestrzenią nazw równą folderowi, każde żądanie z oznaczeniem uprawnień, a kod aplikacji, handlerów zapytań i API nie
/// rozpakowuje wyników (<c>Value</c>, <c>Failure</c>, <c>IsSuccess</c>) — wynik metody agregatu wraca do potoku bez zmian;
/// wynik czyta się tylko <c>TryGetValue</c> albo <c>TryGetFailure</c>. Zachowania potoku czytają wynik z definicji.
/// </summary>
public partial class ApplicationStyleTests
{
    private static Assembly Application => typeof(Materials.Application.MaterialsApplication).Assembly;

    /// <summary>Zachowania potoku (logowanie kodu porażki, zapis tylko po sukcesie) — jedyny kod, który czyta wynik wprost.</summary>
    private const string PipelineRoot = "Materials.Application.BuildingBlocks.Pipeline.";

    private static readonly string[] ResultMembers = ["get_Value", "get_Failure", "get_IsSuccess"];

    /// <summary>Zestawy, których kod czyta wyniki przypadków użycia: aplikacja, handlery zapytań (infrastruktura) i API.</summary>
    public static TheoryData<string> ResultReadingAssemblies =>
        [typeof(Materials.Application.MaterialsApplication).Assembly.Location, typeof(Materials.Infrastructure.DependencyInjection).Assembly.Location,
            typeof(Program).Assembly.Location];

    /// <summary>
    /// Wynik czyta się jednolinijkowym strażnikiem (<c>if (!x.TryGetValue(out var v, out var failure)) return failure;</c>),
    /// nigdy blokiem z <c>IsSuccess</c>, <c>Value</c> i <c>Failure!</c> — w aplikacji, w handlerach zapytań i w API.
    /// </summary>
    [Theory]
    [MemberData(nameof(ResultReadingAssemblies))]
    public void Code_does_not_unpack_results(string assembly)
        => CallSites.Of(Assembly.LoadFrom(assembly))
            .Where(c => !c.Caller.StartsWith(PipelineRoot, StringComparison.Ordinal))
            .Where(c => c.DeclaringNamespace == "Materials.Domain.BuildingBlocks" && c.DeclaringType is "Result" or "Result`1"
                        && ResultMembers.Contains(c.Method))
            .Select(c => $"{c.Caller} -> {c.DeclaringType}.{c.Method}")
            .Distinct()
            .Should().BeEmpty();

    /// <summary>
    /// Każda komenda i każde zapytanie mówi, kto może je wykonać: <c>[RequiresScope]</c> (zakres tokenu) albo
    /// <c>[AllowAnonymousRequest]</c> (żądanie otwarte) — potok sprawdza to przed walidacją i handlerem, kimkolwiek jest wołający.
    /// </summary>
    [Fact]
    public void Every_request_requires_a_scope_or_is_marked_anonymous()
        => Application.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(MediatR.IBaseRequest).IsAssignableFrom(t))
            .Where(t => t.GetCustomAttribute<Materials.Application.BuildingBlocks.Security.RequiresScopeAttribute>() is null
                        && t.GetCustomAttribute<Materials.Application.BuildingBlocks.Security.AllowAnonymousRequestAttribute>() is null)
            .Select(t => t.FullName)
            .Should().BeEmpty();

    /// <summary>Jedyne miejsce, które tłumaczy wynik komendy na coś innego: partia zdarzeń klienta (status każdego zdarzenia).</summary>
    private const string ResultTranslationRoot = "Materials.Application.Features.Library.ClientEvents.IngestClientEvents.";

    [Fact]
    public void Only_the_client_event_batch_reads_the_failure_of_a_result()
        => CallSites.Of(Application)
            .Where(c => c.DeclaringNamespace == "Materials.Domain.BuildingBlocks" && c.DeclaringType == "Result" && c.Method == "TryGetFailure")
            .Select(c => c.Caller)
            .Distinct()
            .Should().OnlyContain(caller => caller.StartsWith(ResultTranslationRoot, StringComparison.Ordinal))
            .And.ContainSingle(caller => caller == ResultTranslationRoot + "IngestClientEventsHandler", "wyjątek ma dokładnie jedno miejsce");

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
