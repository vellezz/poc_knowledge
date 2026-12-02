using System.Net;
using Bff.Common.Hosting;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace Bff.Tests;

public class OpenApiDocumentTests
{
    private const string UpdateVariable = "UPDATE_OPENAPI";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_committed_document_is_the_one_the_bff_generates()
    {
        await using var bff = new BffHost(StubDownstream.Json(HttpStatusCode.OK, "{}"));
        await using var scope = bff.Services.CreateAsyncScope();
        var provider = scope.ServiceProvider.GetRequiredKeyedService<IOpenApiDocumentProvider>(BffOpenApiExtensions.DocumentName);
        var document = await provider.GetOpenApiDocumentAsync(Ct);
        var generated = Lf(await document.SerializeAsJsonAsync(OpenApiSpecVersion.OpenApi3_0, Ct)) + "\n";

        var committed = Path.Combine(Repository.Project(), "openapi", $"{Repository.BffProject}_public.json");
        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
            await File.WriteAllTextAsync(committed, generated, Ct);

        Lf(await File.ReadAllTextAsync(committed, Ct)).Should().Be(generated,
            $"zatwierdzony dokument różni się od wygenerowanego; uruchom test z {UpdateVariable}=1 i zatwierdź {committed}");
    }

    private static string Lf(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\\r\\n", "\\n", StringComparison.Ordinal);
}
