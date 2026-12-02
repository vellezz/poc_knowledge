using Materials.Api.Http;
using Materials.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace Materials.IntegrationTests.Http;

[Collection("app")]
public class OpenApiDocumentTests(MaterialsAppFixture fixture)
{
    private const string UpdateVariable = "UPDATE_OPENAPI";

    [Fact]
    public async Task The_committed_document_is_the_one_the_service_generates()
    {
        await using var scope = fixture.CreateScope();
        var provider = scope.ServiceProvider.GetRequiredKeyedService<IOpenApiDocumentProvider>(OpenApiSetup.DocumentName);
        var document = await provider.GetOpenApiDocumentAsync(TestContext.Current.CancellationToken);
        var generated = Lf(await document.SerializeAsJsonAsync(OpenApiSpecVersion.OpenApi3_0, TestContext.Current.CancellationToken)) + "\n";

        var committed = Path.Combine(RepositoryRoot(), "src", "Services", "Materials", "Materials.Api", "openapi", "Materials.Api.json");
        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
            await File.WriteAllTextAsync(committed, generated, TestContext.Current.CancellationToken);

        Lf(await File.ReadAllTextAsync(committed, TestContext.Current.CancellationToken)).Should().Be(generated,
            $"zatwierdzony dokument różni się od wygenerowanego; uruchom test z {UpdateVariable}=1 i zatwierdź {committed}");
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
