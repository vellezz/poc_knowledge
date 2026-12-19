using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Materials.Application.Features.ContentVersions.SaveVersion;
using Materials.Domain.Tests.Markup;
using Materials.IntegrationTests.Catalog;
using Materials.IntegrationTests.Infrastructure;
using static Materials.IntegrationTests.Catalog.AdminApi;
using static Materials.IntegrationTests.Reader.ReaderApi;

namespace Materials.IntegrationTests.Reader;

[Collection("app")]
public class ReferenceQueryTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    private readonly HttpClient _operator = fixture.CreateClient(TestIdentity.Admin("operator", "operator-1"));
    private readonly HttpClient _reviewer = fixture.CreateClient(TestIdentity.Admin("reviewer", "recenzent-1"));
    private readonly HttpClient _reader = fixture.Reader();

    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync()
    {
        _operator.Dispose();
        _reviewer.Dispose();
        _reader.Dispose();
        return ValueTask.CompletedTask;
    }

    private const string EmbeddedQuiz = """
        Treść z quizem.

        :::embed{#e1 kind=quiz code=3id2LcOoG1ViorLJ4Yiby0}
        :::
        """;

    [Fact]
    public async Task References_with_role_checks_return_the_content_embedding_the_quiz_and_role_suggests_does_not()
    {
        var (contentId, _) = await PublishAsync(_operator, "z-quizem", Publishable("Z quizem", EmbeddedQuiz));
        await PublishAsync(_operator, "bez-quizu", Publishable("Bez quizu"));

        var checks = await _reader.ReadOkAsync($"{Routes.Catalog.References}?kind=quiz&code={SampleIds.SenQuiz1}&role=checks");
        checks.Items().Ids().Should().Equal(contentId);

        (await _reader.ReadOkAsync($"{Routes.Catalog.References}?kind=quiz&code={SampleIds.SenQuiz1}&role=suggests")).Items().Should().BeEmpty();
        (await _reader.ReadOkAsync($"{Routes.Catalog.References}?kind=quiz&code={SampleIds.SenQuiz1}")).Items().Ids().Should().Equal(contentId);
    }

    [Fact]
    public async Task A_follow_up_with_role_suggests_is_found_with_role_suggests()
    {
        var (contentId, _) = await PublishAsync(_operator, "co-dalej", Publishable("Co dalej") with
        {
            FollowUps = [new FollowUpItem("exercise", SampleIds.Id1, "Ćwicz", null, false)],
        });

        (await _reader.ReadOkAsync($"{Routes.Catalog.References}?kind=exercise&code={SampleIds.Id1}&role=suggests")).Items().Ids().Should().Equal(contentId);
        (await _reader.ReadOkAsync($"{Routes.Catalog.References}?kind=exercise&code={SampleIds.Id1}&role=checks")).Items().Should().BeEmpty();
        (await _reader.ReadOkAsync($"{Routes.Catalog.References}?kind=quiz&code={SampleIds.Id1}")).Items().Should().BeEmpty("rodzaj musi się zgadzać");
    }

    [Fact]
    public async Task A_content_reference_takes_the_content_id_and_a_term_reference_a_text_code()
    {
        await PutTermAsync(_operator, "melatonina", "pl", "Melatonina", "Hormon.");
        var (target, _) = await PublishAsync(_operator, "rytm", Publishable("Rytm"));
        var (linking, _) = await PublishAsync(_operator, "linkujacy", Publishable("Linkujący", $"Zobacz [rytm](content:{target}) i [melatonina](term:melatonina)."));

        (await _reader.ReadOkAsync($"{Routes.Catalog.References}?kind=content&code={target}")).Items().Ids().Should().Equal(linking);
        (await _reader.ReadOkAsync($"{Routes.Catalog.References}?kind=term&code=melatonina")).Items().Ids().Should().Equal(linking);
        (await _reader.ReadOkAsync($"{Routes.Catalog.References}?kind=content&code={linking}")).Items().Should().BeEmpty();
    }

    [Fact]
    public async Task Only_the_published_version_counts()
    {
        var (contentId, _) = await PublishAsync(_operator, "z-quizem", Publishable("Z quizem", EmbeddedQuiz));
        var draft = await DraftVersionAsync(_operator, contentId, Publishable("Bez quizu"));
        (await _reader.ReadOkAsync($"{Routes.Catalog.References}?kind=quiz&code={SampleIds.SenQuiz1}")).Items().Ids().Should().Equal(contentId);

        foreach (var to in new[] { "in_review", "approved", "published" })
            await TransitionOkAsync(_operator, draft, to);
        (await _reader.ReadOkAsync($"{Routes.Catalog.References}?kind=quiz&code={SampleIds.SenQuiz1}")).Items().Should().BeEmpty();
    }

    [Fact]
    public async Task References_are_paged_with_a_cursor()
    {
        var ids = new List<Guid>();
        for (var i = 0; i < 3; i++)
            ids.Add((await PublishAsync(_operator, $"q-{i}", Publishable($"Q {i}", EmbeddedQuiz))).ContentId);

        var pages = await _reader.WalkAsync($"{Routes.Catalog.References}?kind=quiz&code={SampleIds.SenQuiz1}&limit=2");
        pages.Select(p => p.Count).Should().Equal(2, 1);
        pages.SelectMany(p => p).Ids().Should().Equal(Enumerable.Reverse(ids));
    }

    [Theory]
    [InlineData($"{Routes.Catalog.References}?kind=podcast&code=x", "invalid_parameter")]
    [InlineData($"{Routes.Catalog.References}?code=x", "invalid_parameter")]
    [InlineData($"{Routes.Catalog.References}?kind=quiz", "invalid_parameter")]
    [InlineData($"{Routes.Catalog.References}?kind=quiz&code=sen-quiz-1", "invalid_code")]
    [InlineData($"{Routes.Catalog.References}?kind=content&code=rytm", "invalid_code")]
    [InlineData($"{Routes.Catalog.References}?kind=quiz&code=3id2LcOoG1ViorLJ4Yiby0&role=maybe", "invalid_parameter")]
    [InlineData($"{Routes.Catalog.References}?kind=quiz&code=3id2LcOoG1ViorLJ4Yiby0&limit=51", "invalid_parameter")]
    public async Task Bad_reference_parameters_are_400(string url, string code)
        => await (await _reader.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, code);

    private static List<(Guid ContentId, string Name, Guid VersionId, string Language, string State, string Placement)> Usages(JsonElement json)
        => [.. json.Items().Where(i => i.GetProperty("kind").GetString() == "content").Select(i => (
            i.GetProperty("contentId").GetGuid(), TestNames.NameOf(i.GetProperty("contentId").GetGuid()), i.GetProperty("versionId").GetGuid(),
            i.GetProperty("language").GetString()!, i.GetProperty("state").GetString()!, i.GetProperty("placement").GetString()!))];

    private static List<(Guid CourseId, string Name, Guid VersionId, string Language, string State, string Placement)> CourseUsages(JsonElement json)
        => [.. json.Items().Where(i => i.GetProperty("kind").GetString() == "course").Select(i => (
            i.GetProperty("courseId").GetGuid(), TestNames.NameOf(i.GetProperty("courseId").GetGuid()), i.GetProperty("versionId").GetGuid(),
            i.GetProperty("language").GetString()!, i.GetProperty("state").GetString()!, i.GetProperty("placement").GetString()!))];

    [Fact]
    public async Task Where_used_for_media_reads_the_media_list_and_includes_drafts_of_every_language_and_experience()
    {
        const string body = "![Fazy snu](media:1vBzKnY4HTEUe0WykeWiuJ)";
        var (published, publishedVersion) = await PublishAsync(_operator, "opublikowany", Publishable("Opublikowany", body, "fizjo"));
        var draftContent = await CreateContentAsync(_operator, "szkic");
        var draftVersion = await DraftVersionAsync(_operator, draftContent, Publishable("Szkic", body), "en");
        await PublishAsync(_operator, "inne-medium", Publishable("Inne", "![x](media:0000000000000000000009)"));

        var json = await _reviewer.ReadOkAsync($"{Routes.Editorial.WhereUsed}?kind=media&code={SampleIds.FazySnu}");
        var usages = Usages(json);

        json.Items().Select(i => i.GetProperty("title").GetString()).Should().BeEquivalentTo("Opublikowany", "Szkic");
        usages.Should().BeEquivalentTo([
            (published, "opublikowany", publishedVersion, "pl", "published", "body"),
            (draftContent, "szkic", draftVersion, "en", "draft", "body"),
        ]);
    }

    [Fact]
    public async Task Where_used_for_media_skips_withdrawn_versions_and_lists_the_persons_with_that_photo()
    {
        const string body = "![Fazy snu](media:1vBzKnY4HTEUe0WykeWiuJ)";
        var (contentId, withdrawn) = await PublishAsync(_operator, "zastapiony", Publishable("Stary", body));
        var replacement = await DraftVersionAsync(_operator, contentId, Publishable("Nowy"));
        foreach (var to in new[] { "in_review", "approved", "published" })
            await TransitionOkAsync(_operator, replacement, to);
        (await _operator.PutAsJsonAsync($"{Routes.Editorial.Persons}/anna/pl", new { name = "Anna", photoMediaCode = SampleIds.FazySnu }, Ct))
            .EnsureSuccessStatusCode();

        var json = await _reviewer.ReadOkAsync($"{Routes.Editorial.WhereUsed}?kind=media&code={SampleIds.FazySnu}");

        Usages(json).Should().BeEmpty("wersja {0} jest wycofana", withdrawn);
        var person = json.Items().Should().ContainSingle().Which;
        person.GetProperty("kind").GetString().Should().Be("person");
        person.GetProperty("personCode").GetString().Should().Be("anna");
        person.GetProperty("title").GetString().Should().Be("Anna");
        person.GetProperty("language").GetString().Should().Be("pl");
        person.GetProperty("versionId").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Where_used_for_a_quiz_lists_versions_in_any_state_with_the_placement()
    {
        var (contentId, v1) = await PublishAsync(_operator, "sen", Publishable("Sen", EmbeddedQuiz));
        var v2 = await DraftVersionAsync(_operator, contentId, Publishable("Sen 2") with
        {
            FollowUps = [new FollowUpItem("quiz", SampleIds.SenQuiz1, "Quiz", null, false)],
        });
        await PublishAsync(_operator, "inny", Publishable("Inny"));

        var usages = Usages(await _reviewer.ReadOkAsync($"{Routes.Editorial.WhereUsed}?kind=quiz&code={SampleIds.SenQuiz1}"));

        usages.Should().BeEquivalentTo([
            (contentId, "sen", v1, "pl", "published", "body"),
            (contentId, "sen", v2, "pl", "draft", "follow_up"),
        ]);
    }

    [Fact]
    public async Task Where_used_takes_the_id_of_a_content_and_the_text_code_of_a_term()
    {
        await PutTermAsync(_operator, "melatonina", "pl", "Melatonina", "Hormon.");
        var (rytm, _) = await PublishAsync(_operator, "rytm", Publishable("Rytm"));
        var linking = await CreateContentAsync(_operator, "linkujacy");
        var version = await DraftVersionAsync(_operator, linking, Publishable("Linkujący", $"Zobacz [rytm](content:{rytm}) i [melatonina](term:melatonina)."));

        Usages(await _reviewer.ReadOkAsync($"{Routes.Editorial.WhereUsed}?kind=content&code={rytm}")).Should().BeEquivalentTo([(linking, "linkujacy", version, "pl", "draft", "body")]);
        Usages(await _reviewer.ReadOkAsync($"{Routes.Editorial.WhereUsed}?kind=term&code=melatonina")).Should().BeEquivalentTo([(linking, "linkujacy", version, "pl", "draft", "body")]);
    }

    private static string CourseBody(Guid rytm) => $$"""
        Kurs z quizem.

        :::embed{#e1 kind=quiz code=3id2LcOoG1ViorLJ4Yiby0}
        :::

        ![Fazy snu](media:1vBzKnY4HTEUe0WykeWiuJ)

        Zobacz [rytm](content:{{rytm}}) i [melatonina](term:melatonina).
        """;

    [Fact]
    public async Task Where_used_lists_course_versions_whose_body_names_the_element_after_the_contents_with_their_kind()
    {
        await PutTermAsync(_operator, "melatonina", "pl", "Melatonina", "Hormon.");
        var (contentId, contentVersion) = await PublishAsync(_operator, "rytm", Publishable("Rytm", EmbeddedQuiz));
        var (courseId, source, rowVersion) = await CourseApi.CreateCourseDraftAsync(_operator, "kurs-snu");
        await CourseApi.SaveCourseOkAsync(_operator, source, rowVersion, CourseApi.CourseCommand("Kurs") with { BodyMarkdown = CourseBody(contentId) });
        var (translation, _) = await CourseApi.CreateCourseVersionAsync(_operator, courseId, "en", source);
        List<(Guid, string, Guid, string, string, string)> courseVersions =
            [(courseId, "kurs-snu", translation, "en", "draft", "body"), (courseId, "kurs-snu", source, "pl", "draft", "body")];

        var quiz = await _reviewer.ReadOkAsync($"{Routes.Editorial.WhereUsed}?kind=quiz&code={SampleIds.SenQuiz1}");
        quiz.Items().Select(i => i.GetProperty("kind").GetString()).Should().Equal("content", "course", "course");
        Usages(quiz).Should().Equal((contentId, "rytm", contentVersion, "pl", "published", "body"));
        CourseUsages(quiz).Should().Equal(courseVersions);
        quiz.Items().First().GetProperty("courseId").ValueKind.Should().Be(JsonValueKind.Null);
        quiz.Items().Last().GetProperty("contentId").ValueKind.Should().Be(JsonValueKind.Null);

        foreach (var url in new[] { $"kind=media&code={SampleIds.FazySnu}", $"kind=content&code={contentId}", "kind=term&code=melatonina" })
        {
            var usages = await _reviewer.ReadOkAsync($"{Routes.Editorial.WhereUsed}?{url}");
            Usages(usages).Should().BeEmpty(url);
            CourseUsages(usages).Should().Equal(courseVersions, url);
        }
    }

    [Theory]
    [InlineData($"{Routes.Editorial.WhereUsed}?kind=podcast&code=x", "invalid_parameter")]
    [InlineData($"{Routes.Editorial.WhereUsed}?kind=media", "invalid_parameter")]
    [InlineData($"{Routes.Editorial.WhereUsed}?kind=media&code=fazy-snu", "invalid_code")]
    [InlineData($"{Routes.Editorial.WhereUsed}?kind=tool&code=0000", "invalid_code")]
    [InlineData($"{Routes.Editorial.WhereUsed}?kind=content&code=rytm", "invalid_code")]
    public async Task Bad_where_used_parameters_are_400(string url, string code)
        => await (await _reviewer.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, code);
}
