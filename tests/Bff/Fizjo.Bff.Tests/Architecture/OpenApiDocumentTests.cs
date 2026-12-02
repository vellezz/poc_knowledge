using Fizjo.Bff.Tests.Infrastructure;

namespace Fizjo.Bff.Tests.Architecture;

public class OpenApiDocumentTests
{
    private const string Document = "Fizjo.Bff_public.json";

    [Fact]
    public void The_committed_document_is_the_one_the_build_generates()
    {
        var project = Repository.Project("Fizjo.Bff");
        var committed = Path.Combine(project, "openapi", Document);
        var generated = Path.Combine(project, "obj", "openapi", Document);

        File.Exists(generated).Should().BeTrue("build projektu BFF-a generuje dokument do obj/openapi");
        File.Exists(committed).Should().BeTrue("dokument BFF-a jest zatwierdzony w openapi/");
        Lf(committed).Should().Be(Lf(generated),
            "uruchom `dotnet build src/Bff/Fizjo.Bff --no-incremental -p:UpdateOpenApiDocument=true` i zatwierdź openapi/" + Document);
    }

    private static string Lf(string path) => File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal);
}
