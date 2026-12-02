using Mental.Bff.Tests.Infrastructure;

namespace Mental.Bff.Tests.Architecture;

/// <summary>
/// Publiczny dokument OpenAPI BFF-a (<c>src/Bff/Mental.Bff/openapi/Mental.Bff_public.json</c>) jest zatwierdzony i musi
/// być tym, który generuje build (<c>obj/openapi</c>). Po zmianie API BFF-a:
/// <c>dotnet build src/Bff/Mental.Bff --no-incremental -p:UpdateOpenApiDocument=true</c> i zatwierdzić zmieniony plik.
/// </summary>
public class OpenApiDocumentTests
{
    private const string Document = "Mental.Bff_public.json";

    [Fact]
    public void The_committed_document_is_the_one_the_build_generates()
    {
        var project = Repository.Project("Mental.Bff");
        var committed = Path.Combine(project, "openapi", Document);
        var generated = Path.Combine(project, "obj", "openapi", Document);

        File.Exists(generated).Should().BeTrue("build projektu BFF-a generuje dokument do obj/openapi");
        File.Exists(committed).Should().BeTrue("dokument BFF-a jest zatwierdzony w openapi/");
        Lf(committed).Should().Be(Lf(generated),
            "uruchom `dotnet build src/Bff/Mental.Bff --no-incremental -p:UpdateOpenApiDocument=true` i zatwierdź openapi/" + Document);
    }

    /// <summary>Treść bez końców linii systemu (git może zamienić LF na CRLF przy pobraniu na Windows).</summary>
    private static string Lf(string path) => File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal);
}
