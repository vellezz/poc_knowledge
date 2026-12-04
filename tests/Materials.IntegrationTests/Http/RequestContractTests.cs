using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Materials.Domain.Markup;
using Materials.IntegrationTests.Infrastructure;
using static Materials.IntegrationTests.Catalog.AdminApi;
using static Materials.IntegrationTests.Catalog.CourseApi;

namespace Materials.IntegrationTests.Http;

[Collection("app")]
public class RequestContractTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));
    private readonly HttpClient _reader = fixture.CreateClient(TestIdentity.Reader("czytelnik-1", "mental", "pl"));

    public async ValueTask InitializeAsync()
    {
        await fixture.ResetAsync();
        await Reader.ReaderApi.PutTagAsync(_operator, "sen", "pl", "Sen");
        await Reader.ReaderApi.PutPersonAsync(_operator, "anna", "pl", "Anna");
    }

    public ValueTask DisposeAsync()
    {
        _operator.Dispose();
        _reader.Dispose();
        return ValueTask.CompletedTask;
    }

    private sealed record Prepared(HttpClient Client, HttpMethod Method, string Url, string? IfMatch, JsonObject Body);

    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..(prefix.Length + 13)];

    private static readonly JsonDocumentLoader Spec = new();

    public static TheoryData<string> BodyOperations()
    {
        var data = new TheoryData<string>();
        foreach (var (operationId, _) in Spec.BodyOperations())
            data.Add(operationId);
        return data;
    }

    private Dictionary<string, Func<Task<Prepared>>> Samples => new()
    {
        ["EditorialContents_Create"] = () => Task.FromResult(new Prepared(_operator, HttpMethod.Post, Routes.Editorial.Contents, null,
            new JsonObject { ["slug"] = Unique("m"), ["type"] = "article" })),
        ["EditorialContents_AddVersion"] = async () =>
        {
            var id = await CreateContentAsync(_operator, Unique("m"));
            return new Prepared(_operator, HttpMethod.Post, $"{Routes.Editorial.Contents}/{id}/versions", null,
                new JsonObject { ["language"] = "pl", ["fromVersionId"] = null });
        },
        ["EditorialCourses_Create"] = () => Task.FromResult(new Prepared(_operator, HttpMethod.Post, Routes.Editorial.Courses, null,
            new JsonObject { ["slug"] = Unique("k") })),
        ["EditorialCourses_AddVersion"] = async () =>
        {
            var id = await CreateCourseAsync(_operator, Unique("k"));
            return new Prepared(_operator, HttpMethod.Post, $"{Routes.Editorial.Courses}/{id}/versions", null,
                new JsonObject { ["language"] = "pl", ["fromVersionId"] = null });
        },
        ["EditorialVersions_Save"] = async () =>
        {
            var (_, versionId, rowVersion) = await CreateDraftAsync(_operator, Unique("m"));
            return new Prepared(_operator, HttpMethod.Put, $"{Routes.Editorial.Versions}/{versionId}", rowVersion, new JsonObject
            {
                ["title"] = "Sen", ["summary"] = "O śnie.", ["durationSec"] = 60, ["level"] = "basic", ["ageBand"] = "adult",
                ["reviewDueAt"] = "2030-01-01", ["isMajorChange"] = true, ["completionPercent"] = 90, ["completionMinSec"] = 30,
                ["minAppVersion"] = "1.0.0", ["allowOffline"] = true, ["offlineSizeBytes"] = 1000, ["bodyMarkdown"] = "Treść.",
                ["experiences"] = new JsonArray("mental"), ["tags"] = new JsonArray("sen"),
                ["persons"] = new JsonArray(new JsonObject { ["personCode"] = "anna", ["role"] = "author" }),
                ["sources"] = new JsonArray(new JsonObject { ["code"] = "s1", ["text"] = "Źródło.", ["url"] = "https://example.org", ["doi"] = "10.1000/x" }),
                ["followUps"] = new JsonArray(new JsonObject
                {
                    ["kind"] = "quiz", ["code"] = ExternalId.Format(Guid.NewGuid()), ["label"] = "Quiz", ["role"] = "suggests",
                    ["requiredForCompletion"] = false,
                }),
            });
        },
        ["EditorialCourseVersions_Save"] = async () =>
        {
            var lesson = await CreateContentAsync(_operator, Unique("l"));
            var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_operator, Unique("k"));
            return new Prepared(_operator, HttpMethod.Put, $"{Routes.Editorial.CourseVersions}/{versionId}", rowVersion, new JsonObject
            {
                ["title"] = "Kurs", ["summary"] = "O kursie.", ["durationSec"] = 600, ["level"] = "basic", ["ageBand"] = "adult",
                ["reviewDueAt"] = "2030-01-01", ["isMajorChange"] = true, ["bodyMarkdown"] = "Wstęp.",
                ["experiences"] = new JsonArray("mental"), ["tags"] = new JsonArray("sen"),
                ["modules"] = new JsonArray(new JsonObject { ["title"] = "Moduł", ["lessons"] = new JsonArray(lesson.ToString()) }),
            });
        },
        ["EditorialVersions_Transition"] = async () =>
        {
            var (_, versionId, rowVersion) = await CreateDraftAsync(_operator, Unique("m"));
            await SaveOkAsync(_operator, versionId, rowVersion, Command("Treść.") with { Experiences = ["mental"], CompletionPercent = 100 });
            return new Prepared(_operator, HttpMethod.Post, $"{Routes.Editorial.Versions}/{versionId}/transitions", null,
                new JsonObject { ["action"] = "submit", ["comment"] = "Do recenzji." });
        },
        ["EditorialCourseVersions_Transition"] = async () =>
        {
            var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_operator, Unique("k"));
            await SaveCourseOkAsync(_operator, versionId, rowVersion, CourseCommand("Kurs"));
            return new Prepared(_operator, HttpMethod.Post, $"{Routes.Editorial.CourseVersions}/{versionId}/transitions", null,
                new JsonObject { ["action"] = "submit", ["comment"] = "Do recenzji." });
        },
        ["EditorialTags_Upsert"] = () => Task.FromResult(new Prepared(_operator, HttpMethod.Put, $"{Routes.Editorial.Tags}/{Unique("t")}/pl", null,
            new JsonObject { ["name"] = "Tag" })),
        ["EditorialPersons_Upsert"] = () => Task.FromResult(new Prepared(_operator, HttpMethod.Put, $"{Routes.Editorial.Persons}/{Unique("p")}/pl", null,
            new JsonObject { ["name"] = "Osoba", ["title"] = "dr", ["bio"] = "Bio.", ["photoMediaCode"] = ExternalId.Format(Guid.NewGuid()) })),
        ["EditorialTerms_Upsert"] = () => Task.FromResult(new Prepared(_operator, HttpMethod.Put, $"{Routes.Editorial.Terms}/{Unique("p")}/pl", null,
            new JsonObject { ["name"] = "Pojęcie", ["definition"] = "Definicja." })),
        ["EditorialExperiences_Upsert"] = () => Task.FromResult(new Prepared(_operator, HttpMethod.Put, $"{Routes.Editorial.Experiences}/{Unique("e")}", null,
            new JsonObject { ["name"] = "Experience" })),
        ["EditorialLanguages_Upsert"] = () => Task.FromResult(new Prepared(_operator, HttpMethod.Put, $"{Routes.Editorial.Languages}/{Unique("j")[..10]}", null,
            new JsonObject { ["name"] = "Język", ["collation"] = "Polish_100_CI_AI" })),
        ["CatalogContents_Batch"] = () => Task.FromResult(new Prepared(_reader, HttpMethod.Post, Routes.Catalog.ContentsBatch, null,
            new JsonObject { ["ids"] = new JsonArray(Guid.NewGuid().ToString()), ["slugs"] = new JsonArray("sen") })),
        ["MeEvents_Ingest"] = () => Task.FromResult(new Prepared(_reader, HttpMethod.Post, Routes.Me.Events, null, new JsonObject
        {
            ["events"] = new JsonArray(new JsonObject
            {
                ["clientEventId"] = Guid.NewGuid().ToString(), ["type"] = "progress", ["occurredAt"] = "2026-11-01T10:00:00Z",
                ["contentId"] = Guid.NewGuid().ToString(), ["versionId"] = Guid.NewGuid().ToString(), ["progressPercent"] = 10,
                ["position"] = 1, ["timeSpentSecDelta"] = 1,
            }),
        })),
    };

    [Theory]
    [MemberData(nameof(BodyOperations))]
    public async Task Required_fields_are_exactly_the_ones_the_service_rejects_when_missing(string operationId)
    {
        Samples.Should().ContainKey(operationId, "każda operacja z ciałem potrzebuje próbki w tym teście");
        var schema = Spec.BodyOperations().Single(o => o.OperationId == operationId).Schema;

        var sample = await Samples[operationId]();
        var baseline = await SendAsync(sample, sample.Body);
        baseline.IsSuccessStatusCode.Should().BeTrue($"{operationId}: próbka musi przejść — {await baseline.Content.ReadAsStringAsync(Ct)}");

        var checkedRequired = 0;
        foreach (var (path, required) in Spec.Fields(schema, sample.Body))
        {
            var prepared = await Samples[operationId]();
            var body = (JsonObject)prepared.Body.DeepClone();
            Remove(body, path);
            var response = await SendAsync(prepared, body);
            var text = await response.Content.ReadAsStringAsync(Ct);
            if (required)
            {
                checkedRequired++;
                response.StatusCode.Should().Be(HttpStatusCode.BadRequest, $"{operationId}: brak wymaganego {string.Join('.', path)} — {text}");
                JsonNode.Parse(text)!["code"]!.GetValue<string>().Should().Be("bad_request");
            }
            else
            {
                response.IsSuccessStatusCode.Should().BeTrue($"{operationId}: brak niewymaganego {string.Join('.', path)} — {text}");
            }
        }

        if (Spec.Required(schema).Count > 0)
            checkedRequired.Should().BePositive();
    }

    [Fact]
    public async Task A_request_the_binder_cannot_read_names_the_field()
    {
        var missingMember = await _operator.PostAsync(Routes.Editorial.Contents, new StringContent("{\"slug\":\"sen\"}", Encoding.UTF8, "application/json"), Ct);
        var wrongType = await _reader.PostAsync(Routes.Me.Events, new StringContent("{\"events\":[{\"clientEventId\":7}]}", Encoding.UTF8, "application/json"), Ct);
        var queryValue = await _reader.GetAsync(Routes.Catalog.Contents + "?limit=abc", Ct);
        var noBody = await _operator.PostAsync(Routes.Editorial.Contents, new StringContent(string.Empty, Encoding.UTF8, "application/json"), Ct);

        (await FieldsAsync(missingMember)).Should().Equal([null]);
        (await FieldsAsync(wrongType)).Should().Equal("events[0].clientEventId");
        (await FieldsAsync(queryValue)).Should().Equal("limit");
        (await FieldsAsync(noBody)).Should().Equal([null]);
    }

    [Fact]
    public async Task A_request_the_binder_cannot_read_is_answered_without_framework_text()
    {
        var missingMember = await _operator.PostAsync(Routes.Editorial.Contents, new StringContent("{\"slug\":\"sen\"}", Encoding.UTF8, "application/json"), Ct);
        var brokenJson = await _operator.PostAsync(Routes.Editorial.Contents, new StringContent("{\"slug\":", Encoding.UTF8, "application/json"), Ct);
        var wrongType = await _reader.PostAsync(Routes.Me.Events, new StringContent("{\"events\":[{\"clientEventId\":7}]}", Encoding.UTF8, "application/json"), Ct);
        var queryValue = await _reader.GetAsync(Routes.Catalog.Contents + "?limit=abc", Ct);
        var noBody = await _operator.PostAsync(Routes.Editorial.Contents, new StringContent(string.Empty, Encoding.UTF8, "application/json"), Ct);

        const string unreadableJson = "Treści JSON nie da się odczytać: brakuje wymaganego pola albo wartość ma zły typ.";
        (await MessagesAsync(missingMember)).Should().Equal(unreadableJson);
        (await MessagesAsync(brokenJson)).Should().Equal(unreadableJson);
        (await MessagesAsync(wrongType)).Should().Equal(unreadableJson);
        (await MessagesAsync(queryValue)).Should().Equal("Wartość 'abc' ma zły format.");
        (await MessagesAsync(noBody)).Should().Equal("Żądanie wymaga treści.");
    }

    private static async Task<List<string?>> MessagesAsync(HttpResponseMessage response)
    {
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "bad_request");
        return [.. problem.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("message").GetString())];
    }

    private static async Task<List<string?>> FieldsAsync(HttpResponseMessage response)
    {
        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "bad_request");
        return [.. problem.GetProperty("errors").EnumerateArray().Select(e =>
        {
            e.GetProperty("code").GetString().Should().Be("invalid_value");
            e.GetProperty("message").GetString().Should().NotBeNullOrEmpty();
            return e.GetProperty("field").GetString();
        })];
    }

    private static Task<HttpResponseMessage> SendAsync(Prepared prepared, JsonObject body)
    {
        var request = new HttpRequestMessage(prepared.Method, prepared.Url)
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        if (prepared.IfMatch is not null)
            request.Headers.TryAddWithoutValidation("If-Match", prepared.IfMatch);
        return prepared.Client.SendAsync(request, Ct);
    }

    private static void Remove(JsonObject body, IReadOnlyList<string> path)
    {
        JsonNode node = body;
        foreach (var step in path.Take(path.Count - 1))
            node = int.TryParse(step, out var index) ? node[index]! : node[step]!;
        ((JsonObject)node).Remove(path[^1]);
    }

    private sealed class JsonDocumentLoader
    {
        private readonly Lazy<JsonNode> _document = new(() =>
            JsonNode.Parse(File.ReadAllText(Path.Combine(Repository.Root(), "src", "Services", "Materials", "Materials.Api", "openapi", "Materials.Api.json")))!);

        private JsonNode Document => _document.Value;

        public IEnumerable<(string OperationId, JsonObject Schema)> BodyOperations()
            => Document["paths"]!.AsObject()
                .SelectMany(p => p.Value!.AsObject().Select(o => o.Value!))
                .Where(o => o["requestBody"]?["content"]?["application/json"]?["schema"] is not null)
                .Select(o => ((string)o["operationId"]!, Resolve(o["requestBody"]!["content"]!["application/json"]!["schema"]!)));

        public JsonObject Resolve(JsonNode schema)
            => schema["$ref"] is { } reference
                ? Document["components"]!["schemas"]![((string)reference!).Split('/')[^1]]!.AsObject()
                : schema.AsObject();

        public HashSet<string> Required(JsonObject schema)
            => [.. schema["required"]?.AsArray().Select(r => (string)r!) ?? []];

        public IEnumerable<(IReadOnlyList<string> Path, bool Required)> Fields(JsonObject schema, JsonObject sample, IReadOnlyList<string>? prefix = null)
        {
            prefix ??= [];
            var required = Required(schema);
            var properties = schema["properties"]?.AsObject() ?? [];
            foreach (var (name, propertySchema) in properties)
            {
                var present = sample.ContainsKey(name);
                if (required.Contains(name) || present)
                    yield return ([.. prefix, name], required.Contains(name));

                if (!present || propertySchema is null)
                    continue;
                var value = sample[name];
                if (value is JsonObject nested && Resolve(propertySchema) is { } nestedSchema && nestedSchema["properties"] is not null)
                {
                    foreach (var field in Fields(nestedSchema, nested, [.. prefix, name]))
                        yield return field;
                }
                else if (value is JsonArray { Count: > 0 } array && array[0] is JsonObject element && propertySchema["items"] is { } items)
                {
                    foreach (var field in Fields(Resolve(items), element, [.. prefix, name, "0"]))
                        yield return field;
                }
            }
        }
    }
}
