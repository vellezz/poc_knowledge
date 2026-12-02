using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Materials.Domain.Markup;
using Materials.IntegrationTests.Infrastructure;
using static Materials.IntegrationTests.Catalog.AdminApi;
using static Materials.IntegrationTests.Catalog.CourseApi;

namespace Materials.IntegrationTests.Http;

/// <summary>
/// Kontrakt ciał żądań w OpenAPI (<c>src/Services/Materials/Materials.Api/openapi/Materials.Api.json</c>) zgadza się z tym, co serwis robi: dla KAŻDEJ
/// operacji z ciałem JSON i każdego obiektu w nim (także zagnieżdżonego: osoby, źródła, moduły, zdarzenia …) usunięcie pola
/// oznaczonego <c>required</c> kończy się odrzuceniem (400/422), a usunięcie każdego obecnego w próbce pola niewymaganego —
/// sukcesem. Nowa operacja z ciałem bez próbki w <see cref="Samples"/> oblewa test, więc reguła nie może się rozjechać.
/// </summary>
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

    /// <summary>Przygotowane żądanie: klient, metoda, adres, opcjonalny <c>If-Match</c> i próbka ciała przechodząca walidację.</summary>
    private sealed record Prepared(HttpClient Client, HttpMethod Method, string Url, string? IfMatch, JsonObject Body);

    private static string Unique(string prefix) => $"{prefix}-{Guid.NewGuid():N}"[..(prefix.Length + 13)];

    private static readonly JsonDocumentLoader Spec = new();

    /// <summary>Operacje z ciałem JSON w zatwierdzonym dokumencie.</summary>
    public static TheoryData<string> BodyOperations()
    {
        var data = new TheoryData<string>();
        foreach (var (operationId, _) in Spec.BodyOperations())
            data.Add(operationId);
        return data;
    }

    /// <summary>Operacja obiegu na wersji materiału doprowadzonej do stanu wyjściowego ścieżką <paramref name="path"/>.</summary>
    private async Task<Prepared> WorkflowSampleAsync(string action, params string[] path)
    {
        var (_, versionId, rowVersion) = await CreateDraftAsync(_operator, Unique("m"));
        await SaveOkAsync(_operator, versionId, rowVersion, Command("Treść.") with { Experiences = ["mental"], CompletionPercent = 100 });
        foreach (var to in path)
        {
            (await VersionWorkflow.TransitionAsync(_operator, versionId, to)).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        return new Prepared(_operator, HttpMethod.Post, $"{Routes.Editorial.Versions}/{versionId}/{action}", null,
            new JsonObject { ["comment"] = "Komentarz." });
    }

    /// <summary>Próbka każdej operacji z ciałem (świeży stan przy każdym wywołaniu — próba może zmienić dane).</summary>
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
                ["reviewDueAt"] = "2030-01-01", ["isMajorChange"] = true,
                ["experiences"] = new JsonArray("mental"), ["tags"] = new JsonArray("sen"),
                ["modules"] = new JsonArray(new JsonObject { ["title"] = "Moduł", ["lessons"] = new JsonArray(lesson.ToString()) }),
            });
        },
        ["EditorialVersions_Submit"] = () => WorkflowSampleAsync(Routes.Editorial.VersionActions.Submit),
        ["EditorialVersions_Approve"] = () => WorkflowSampleAsync(Routes.Editorial.VersionActions.Approve, "in_review"),
        ["EditorialVersions_Reject"] = () => WorkflowSampleAsync(Routes.Editorial.VersionActions.Reject, "in_review"),
        ["EditorialVersions_SendBack"] = () => WorkflowSampleAsync(Routes.Editorial.VersionActions.SendBack, "in_review", "approved"),
        ["EditorialVersions_Publish"] = () => WorkflowSampleAsync(Routes.Editorial.VersionActions.Publish, "in_review", "approved"),
        ["EditorialVersions_Withdraw"] = () => WorkflowSampleAsync(Routes.Editorial.VersionActions.Withdraw, "in_review", "approved", "published"),
        ["EditorialCourseVersions_Transition"] = async () =>
        {
            var (_, versionId, rowVersion) = await CreateCourseDraftAsync(_operator, Unique("k"));
            await SaveCourseOkAsync(_operator, versionId, rowVersion, CourseCommand("Kurs"));
            return new Prepared(_operator, HttpMethod.Post, $"{Routes.Editorial.CourseVersions}/{versionId}/transitions", null,
                new JsonObject { ["to"] = "in_review", ["comment"] = "Do recenzji." });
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
                ((int)response.StatusCode).Should().BeOneOf([400, 422], $"{operationId}: brak wymaganego {string.Join('.', path)} — {text}");
            }
            else
            {
                response.IsSuccessStatusCode.Should().BeTrue($"{operationId}: brak niewymaganego {string.Join('.', path)} — {text}");
            }
        }

        if (Spec.Required(schema).Count > 0)
            checkedRequired.Should().BePositive();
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

    /// <summary>Usuwa pole pod ścieżką (nazwa właściwości albo indeks tablicy jako tekst).</summary>
    private static void Remove(JsonObject body, IReadOnlyList<string> path)
    {
        JsonNode node = body;
        foreach (var step in path.Take(path.Count - 1))
            node = int.TryParse(step, out var index) ? node[index]! : node[step]!;
        ((JsonObject)node).Remove(path[^1]);
    }

    /// <summary>Zatwierdzony dokument OpenAPI: operacje z ciałem, schematy i pola (z rozwinięciem odwołań).</summary>
    private sealed class JsonDocumentLoader
    {
        private readonly Lazy<JsonNode> _document = new(() =>
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Materials.sln")))
                directory = directory.Parent;
            return JsonNode.Parse(File.ReadAllText(Path.Combine(directory!.FullName, "src", "Services", "Materials", "Materials.Api", "openapi", "Materials.Api.json")))!;
        });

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

        /// <summary>Każde pole obecne w próbce (i każde wymagane) z informacją, czy jest wymagane; obiekty w tablicach przez element 0.</summary>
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
