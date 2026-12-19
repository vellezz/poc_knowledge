using System.Net;

namespace Admin.Bff.Tests.Http;

/// <summary>The panel generates its types from this document.</summary>
public class OpenApiDocumentTests
{
    private const string UpdateVariable = "UPDATE_OPENAPI";

    [Fact]
    public async Task The_document_committed_with_the_panel_is_the_one_the_bff_generates()
    {
        await using var bff = new BffHost(StubDownstream.Json(HttpStatusCode.OK, "{}"));
        var generated = Lf(await bff.ClientWithToken(null).GetStringAsync("/openapi/public.json", TestContext.Current.CancellationToken)).TrimEnd() + "\n";

        var committed = Path.Combine(RepositoryRoot(), "src", "Web", "materials-editorial", "openapi", "admin-bff.json");
        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
            await File.WriteAllTextAsync(committed, generated, TestContext.Current.CancellationToken);

        Lf(await File.ReadAllTextAsync(committed, TestContext.Current.CancellationToken)).Should().Be(generated,
            $"zatwierdzony dokument różni się od wygenerowanego; uruchom test z {UpdateVariable}=1, potem „npm run api” w panelu i zatwierdź {committed}");
    }

    private static string Lf(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\\r\\n", "\\n", StringComparison.Ordinal);

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Materials.sln")))
            directory = directory.Parent;
        return directory?.FullName ?? throw new InvalidOperationException("Nie znaleziono katalogu repozytorium (Materials.sln).");
    }
}
