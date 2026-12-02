using System.Text.Json.Nodes;

namespace Materials.ArchitectureTests;

public class OpenApiDocumentTests
{
    private static readonly string[] Methods = ["get", "put", "post", "delete", "patch"];

    private static JsonNode Document
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Materials.sln")))
                directory = directory.Parent;
            var root = directory?.FullName ?? throw new InvalidOperationException("Nie znaleziono katalogu repozytorium (Materials.sln).");
            return JsonNode.Parse(File.ReadAllText(Path.Combine(root, "src", "Services", "Materials", "Materials.Api", "openapi", "Materials.Api.json")))!;
        }
    }

    [Fact]
    public void Operation_ids_are_controller_and_action_and_unique()
    {
        var ids = Document["paths"]!.AsObject()
            .SelectMany(path => path.Value!.AsObject().Where(op => Methods.Contains(op.Key)))
            .Select(op => (string?)op.Value!["operationId"])
            .ToList();

        ids.Should().NotContainNulls().And.OnlyHaveUniqueItems();
        ids.Should().AllSatisfy(id => id.Should().MatchRegex("^[A-Z][A-Za-z]+_[A-Z][A-Za-z]+$"));
        ids.Should().Contain(["CatalogContents_List", "EditorialVersions_Publish", "EditorialCourseVersions_Transition", "MeEvents_Ingest"]);
    }

    [Fact]
    public void Version_saves_require_if_match_and_version_reads_and_writes_return_the_etag()
    {
        var document = Document;
        foreach (var path in new[] { "/v1/editorial/versions/{id}", "/v1/editorial/course-versions/{id}" })
        {
            var put = document["paths"]![path]!["put"]!;
            put["parameters"]!.AsArray().Should().ContainSingle(p => (string?)p!["name"] == "If-Match" && (string?)p!["in"] == "header" && (bool?)p!["required"] == true);
            put["responses"]!["428"].Should().NotBeNull();
            put["responses"]!["200"]!["headers"]!["ETag"].Should().NotBeNull();
            document["paths"]![path]!["get"]!["responses"]!["200"]!["headers"]!["ETag"].Should().NotBeNull();
        }

        document["paths"]!["/v1/editorial/contents/{id}/versions"]!["post"]!["responses"]!["201"]!["headers"]!["ETag"].Should().NotBeNull();
    }
}
