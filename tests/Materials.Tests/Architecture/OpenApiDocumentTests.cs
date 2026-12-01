using System.Text.Json;
using System.Text.Json.Nodes;
using Materials.Shared.Auth;

namespace Materials.Tests.Architecture;

/// <summary>
/// Dokument OpenAPI serwisu (<c>src/Materials/openapi/Materials.json</c>) jest zatwierdzony w repozytorium i musi być
/// tym, który generuje build (<c>src/Materials/obj/openapi/Materials.json</c>). Po zmianie API:
/// <c>dotnet build src/Materials --no-incremental -p:UpdateOpenApiDocument=true</c> i zatwierdzić zmieniony plik.
/// Pozostałe testy pilnują, że z dokumentu da się wygenerować typowanego klienta.
/// </summary>
public class OpenApiDocumentTests
{
    private const string Regenerate = "dokument OpenAPI różni się od wygenerowanego — uruchom `dotnet build src/Materials --no-incremental -p:UpdateOpenApiDocument=true` i zatwierdź src/Materials/openapi/Materials.json";

    private static readonly string[] Methods = ["get", "put", "post", "delete", "patch"];

    private static string Root
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Materials.sln")))
                directory = directory.Parent;
            return directory?.FullName ?? throw new InvalidOperationException("Nie znaleziono katalogu repozytorium (Materials.sln).");
        }
    }

    private static string CommittedPath => Path.Combine(Root, "src", "Materials", "openapi", "Materials.json");

    private static string GeneratedPath => Path.Combine(Root, "src", "Materials", "obj", "openapi", "Materials.json");

    private static JsonNode Document => JsonNode.Parse(File.ReadAllText(CommittedPath))!;

    private static IEnumerable<(string Path, string Method, JsonObject Operation)> Operations()
        => Document["paths"]!.AsObject().SelectMany(path => path.Value!.AsObject()
            .Where(op => Methods.Contains(op.Key))
            .Select(op => (path.Key, op.Key, op.Value!.AsObject())));

    [Fact]
    public void The_committed_document_is_the_one_the_build_generates()
    {
        File.Exists(GeneratedPath).Should().BeTrue("build projektu src/Materials generuje dokument do obj/openapi");
        File.Exists(CommittedPath).Should().BeTrue(Regenerate);

        Normalize(File.ReadAllText(CommittedPath)).Should().Be(Normalize(File.ReadAllText(GeneratedPath)), Regenerate);
    }

    [Fact]
    public void Operation_ids_are_controller_and_action_and_unique()
    {
        var ids = Operations().Select(o => (string?)o.Operation["operationId"]).ToList();

        ids.Should().NotContainNulls().And.OnlyHaveUniqueItems();
        ids.Should().AllSatisfy(id => id.Should().MatchRegex("^[A-Z][A-Za-z]+_[A-Z][A-Za-z]+$"));
        ids.Should().Contain(["CatalogContents_List", "EditorialVersions_Transition", "MeEvents_Ingest"]);
    }

    [Fact]
    public void Every_operation_requires_the_bearer_token_and_names_its_scopes()
    {
        Document["components"]!["securitySchemes"]!["Bearer"]!["scheme"]!.GetValue<string>().Should().Be("bearer");

        foreach (var (path, method, operation) in Operations())
        {
            operation["security"]!.AsArray().Should().ContainSingle($"{method} {path}");
            operation["security"]![0]!.AsObject().Select(r => r.Key).Should().Equal(["Bearer"], $"{method} {path}");
            var scopes = operation["x-required-scopes"]!.AsArray().Select(s => s!.GetValue<string>()).ToList();
            scopes.Should().NotBeEmpty($"{method} {path}").And.BeSubsetOf(Scopes.All);
            var expected = path.StartsWith("/v1/catalog", StringComparison.Ordinal) ? Scopes.CatalogRead
                : path.StartsWith("/v1/me", StringComparison.Ordinal) ? Scopes.Activity
                : Scopes.ContentRead;
            scopes.Should().Contain(expected, $"{method} {path}");
        }
    }

    [Fact]
    public void Reader_operations_require_experience_and_reads_require_language()
    {
        var readers = Operations().Where(o => o.Path.StartsWith("/v1/catalog/", StringComparison.Ordinal) || o.Path.StartsWith("/v1/me/", StringComparison.Ordinal)).ToList();
        readers.Should().NotBeEmpty();

        foreach (var (path, method, operation) in readers)
        {
            var query = (operation["parameters"]?.AsArray() ?? []).Where(p => (string?)p!["in"] == "query")
                .ToDictionary(p => (string)p!["name"]!, p => (bool?)p!["required"] ?? false);
            query.Should().Contain("experience", true, $"{method} {path}");
            var isEventWrite = path == "/v1/me/events";
            if (isEventWrite)
                query.Should().NotContainKey("language");
            else
                query.Should().Contain("language", true, $"{method} {path}");
        }
    }

    [Fact]
    public void Every_operation_declares_a_typed_success_and_problem_json_errors()
    {
        foreach (var (path, method, operation) in Operations())
        {
            var responses = operation["responses"]!.AsObject();
            var successes = responses.Where(r => r.Key.StartsWith('2')).ToList();
            successes.Should().NotBeEmpty($"{method} {path}");
            foreach (var (status, response) in successes.Where(r => r.Key != "204"))
                response!["content"]?["application/json"]?["schema"].Should().NotBeNull($"{method} {path} {status} ma typowaną treść");

            foreach (var status in new[] { "401", "403", "500" })
                responses[status]?["content"]?["application/problem+json"]?["schema"]?["$ref"]?.GetValue<string>()
                    .Should().EndWith("/ProblemResponse", $"{method} {path} {status}");
            foreach (var (status, response) in responses.Where(r => r.Key[0] is '4' or '5'))
                response!["content"]?["application/problem+json"].Should().NotBeNull($"{method} {path} {status}");
        }
    }

    [Fact]
    public void The_problem_schema_has_code_and_errors()
    {
        var problem = Document["components"]!["schemas"]!["ProblemResponse"]!["properties"]!.AsObject();

        problem.Select(p => p.Key).Should().Contain(["code", "status", "detail", "errors"]);
        Document["components"]!["schemas"]!["ApiError"]!["properties"]!.AsObject().Select(p => p.Key).Should().Contain(["code", "message"]);
    }

    [Fact]
    public void Validating_writes_declare_422()
        => Operations()
            .Where(o => o.Method is "post" or "put" && o.Path.StartsWith("/v1/editorial/", StringComparison.Ordinal) && !o.Path.EndsWith("/reindex", StringComparison.Ordinal))
            .Where(o => o.Operation["responses"]!["422"] is null)
            .Select(o => $"{o.Method} {o.Path}")
            .Should().BeEmpty();

    /// <summary>Ten sam JSON niezależnie od formatowania i końców linii w opisach (komentarze XML z plików CRLF albo LF).</summary>
    private static string Normalize(string json)
        => JsonNode.Parse(json)!.ToJsonString(new JsonSerializerOptions { WriteIndented = true }).Replace("\\r\\n", "\\n", StringComparison.Ordinal);
}
