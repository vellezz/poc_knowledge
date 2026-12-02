using System.Text.Json.Nodes;
using Materials.Api.Auth;

namespace Materials.ArchitectureTests;

/// <summary>
/// Dokument OpenAPI serwisu (<c>src/Services/Materials/Materials.Api/openapi/Materials.Api.json</c>) jest zatwierdzony w repozytorium
/// i musi być tym, który generuje build (<c>src/Services/Materials/Materials.Api/obj/openapi/Materials.Api.json</c>). Po zmianie API:
/// <c>dotnet build src/Services/Materials/Materials.Api --no-incremental -p:UpdateOpenApiDocument=true</c> i zatwierdzić zmieniony plik.
/// Pozostałe testy pilnują, że z dokumentu da się wygenerować typowanego klienta.
/// </summary>
public class OpenApiDocumentTests
{
    private const string Regenerate = "dokument OpenAPI różni się od wygenerowanego — uruchom `dotnet build src/Services/Materials/Materials.Api --no-incremental -p:UpdateOpenApiDocument=true` i zatwierdź src/Services/Materials/Materials.Api/openapi/Materials.Api.json";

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

    private static string ApiProjectPath => Path.Combine(Root, "src", "Services", "Materials", "Materials.Api");

    private static string CommittedPath => Path.Combine(ApiProjectPath, "openapi", "Materials.Api.json");

    private static string GeneratedPath => Path.Combine(ApiProjectPath, "obj", "openapi", "Materials.Api.json");

    private static JsonNode Document => JsonNode.Parse(File.ReadAllText(CommittedPath))!;

    private static IEnumerable<(string Path, string Method, JsonObject Operation)> Operations()
        => Document["paths"]!.AsObject().SelectMany(path => path.Value!.AsObject()
            .Where(op => Methods.Contains(op.Key))
            .Select(op => (path.Key, op.Key, op.Value!.AsObject())));

    [Fact]
    public void The_committed_document_is_the_one_the_build_generates()
    {
        File.Exists(GeneratedPath).Should().BeTrue("build projektu src/Services/Materials/Materials.Api generuje dokument do obj/openapi");
        File.Exists(CommittedPath).Should().BeTrue(Regenerate);

        // Porównanie bajt w bajt: build pisze LF i opisy bez końców linii systemu (ten sam plik na Windows i Linux).
        File.ReadAllBytes(CommittedPath).Should().Equal(File.ReadAllBytes(GeneratedPath), Regenerate);
        File.ReadAllText(CommittedPath).Should().NotContain("\r\n").And.NotContain("\\r\\n");
    }

    [Fact]
    public void Operation_ids_are_controller_and_action_and_unique()
    {
        var ids = Operations().Select(o => (string?)o.Operation["operationId"]).ToList();

        ids.Should().NotContainNulls().And.OnlyHaveUniqueItems();
        ids.Should().AllSatisfy(id => id.Should().MatchRegex("^[A-Z][A-Za-z]+_[A-Z][A-Za-z]+$"));
        ids.Should().Contain(["CatalogContents_List", "EditorialVersions_Publish", "EditorialCourseVersions_Transition", "MeEvents_Ingest"]);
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

    /// <summary>
    /// Lista <c>required</c> mówi prawdę: serwis pomija pola <c>null</c> (odpowiedzi czytelnika, błędy), a w żądaniach brak
    /// pola to <c>null</c> — pole nullowalne nie może więc być wymagane.
    /// </summary>
    [Fact]
    public void No_property_is_both_required_and_nullable()
        => Schemas()
            .SelectMany(s => (s.Schema["required"]?.AsArray() ?? []).Select(r => (s.Name, Property: r!.GetValue<string>())))
            .Where(x => Schemas().First(s => s.Name == x.Name).Schema["properties"]?[x.Property]?["nullable"]?.GetValue<bool>() == true)
            .Select(x => $"{x.Name}.{x.Property}")
            .Should().BeEmpty();

    /// <summary>Wymagane pola żądań to dokładnie te, których brak serwis odrzuca (422 albo 400 <c>invalid_batch</c>).</summary>
    [Theory]
    [InlineData("TransitionRequest", new[] { "to" })]
    [InlineData("EventRequest", new[] { "clientEventId", "type", "occurredAt" })]
    [InlineData("EventsRequest", new[] { "events" })]
    [InlineData("CreateContentRequest", new[] { "slug", "type" })]
    [InlineData("CreateVersionRequest", new[] { "language" })]
    [InlineData("ContentBatchRequest", new string[0])]
    [InlineData("SaveVersionCommand", new[] { "title" })]
    [InlineData("SaveCourseVersionCommand", new[] { "title" })]
    [InlineData("PersonRef", new[] { "personCode", "role" })]
    [InlineData("CourseModuleItem", new[] { "title" })]
    public void Request_schemas_require_exactly_what_the_service_validates(string schema, string[] required)
    {
        var node = Document["components"]!["schemas"]![schema]!;
        (node["required"]?.AsArray().Select(r => r!.GetValue<string>()).ToList() ?? []).Should().BeEquivalentTo(required);
        foreach (var property in required)
            node["properties"]![property]!["nullable"].Should().BeNull($"{schema}.{property} jest wymagane");
    }

    [Fact]
    public void Version_saves_require_if_match_and_version_reads_and_writes_return_the_etag()
    {
        foreach (var path in new[] { "/v1/editorial/versions/{id}", "/v1/editorial/course-versions/{id}" })
        {
            var put = Document["paths"]![path]!["put"]!;
            put["parameters"]!.AsArray().Should().ContainSingle(p => (string?)p!["name"] == "If-Match" && (string?)p!["in"] == "header" && (bool?)p!["required"] == true);
            put["responses"]!["428"].Should().NotBeNull();
            put["responses"]!["200"]!["headers"]!["ETag"].Should().NotBeNull();
            Document["paths"]![path]!["get"]!["responses"]!["200"]!["headers"]!["ETag"].Should().NotBeNull();
        }

        Document["paths"]!["/v1/editorial/contents/{id}/versions"]!["post"]!["responses"]!["201"]!["headers"]!["ETag"].Should().NotBeNull();
    }

    [Fact]
    public void Reindex_needs_its_own_scope()
        => Document["paths"]!["/v1/editorial/search/reindex"]!["post"]!["x-required-scopes"]!.AsArray().Select(s => s!.GetValue<string>())
            .Should().BeEquivalentTo([Scopes.ContentRead, Scopes.SearchReindex]);

    private static List<(string Name, JsonNode Schema)> Schemas()
        => [.. Document["components"]!["schemas"]!.AsObject().Select(s => (s.Key, s.Value!))];
}
