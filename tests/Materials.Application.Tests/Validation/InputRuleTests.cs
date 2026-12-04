using Materials.Application.Editorial;
using Materials.Application.Features.Contents.CreateContent;
using Materials.Application.Features.ContentVersions;
using Materials.Application.Features.ContentVersions.SaveVersion;
using Materials.Application.Features.ContentVersions.TransitionVersion;
using Materials.Application.Features.Courses.CreateCourse;
using Materials.Application.Features.CourseVersions.SaveCourseVersion;
using Materials.Application.Features.CourseVersions.TransitionCourseVersion;
using Materials.Application.Features.Experiences;
using Materials.Application.Features.Experiences.UpsertExperience;
using Materials.Application.Features.Languages;
using Materials.Application.Features.Languages.UpsertLanguage;
using Materials.Application.Features.Persons;
using Materials.Application.Features.Persons.UpsertPerson;
using Materials.Application.Features.Tags;
using Materials.Application.Features.Tags.UpsertTag;
using Materials.Application.Features.Terms;
using Materials.Application.Features.Terms.UpsertTerm;
using Materials.Application.Tests.Fakes;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Markup;
using MediatR;

namespace Materials.Application.Tests.Validation;

public class InputRuleTests
{
    private static readonly string Quiz = ExternalId.Format(Guid.Parse("7a38d5f0-c6b1-4e92-93a4-2d5f80e7b19c"));

    private readonly PipelineHarness _app = new PipelineHarness().WithScopes(
        MaterialsScopes.ContentRead, MaterialsScopes.ContentWrite, MaterialsScopes.DictionariesWrite);

    private async Task<IReadOnlyList<(string? Field, string Code)>> ErrorsOf<T>(IRequest<T> request)
        where T : Result
    {
        var result = await _app.SendAsync(request);
        _app.UnitOfWork.Log.Should().NotContain(["save", "commit"], "odrzucone żądanie niczego nie zapisuje");
        return [.. result.Failure!.Errors.Select(e => (e.Field, e.Code))];
    }

    private static SaveVersionInput Draft(string title = "Tytuł") => new(
        title, null, null, null, null, null, false, 90, null, null, false, null, "Treść.", ["mental"], ["sen"], [], [], [], []);

    [Fact]
    public async Task Create_content_checks_the_slug_and_then_the_type()
    {
        (await ErrorsOf(new CreateContentCommand("Zły Slug", "wideo"))).Should().Equal(("slug", "invalid_value"));
        (await ErrorsOf(new CreateContentCommand("dobry-slug", "wideo"))).Should().Equal(("type", "invalid_value"));
        (await ErrorsOf(new CreateContentCommand("dobry-slug", "lesson"))).Should().Equal(("type", "invalid_value"));
    }

    [Fact]
    public async Task Create_course_checks_the_slug()
        => (await ErrorsOf(new CreateCourseCommand(""))).Should().Equal(("slug", "invalid_value"));

    [Theory]
    [InlineData("", "required")]
    [InlineData("   ", "required")]
    public async Task Save_version_requires_a_title(string title, string code)
        => (await ErrorsOf(new SaveVersionCommand(Guid.NewGuid(), 1, Draft(title)))).Should().Equal(("title", code));

    [Fact]
    public async Task Save_version_limits_text_fields_and_ranges()
        => (await ErrorsOf(new SaveVersionCommand(Guid.NewGuid(), 1, Draft(new string('x', 301)) with
            {
                Level = new string('x', 33), DurationSec = -1, CompletionPercent = 101, CompletionMinSec = -1, OfflineSizeBytes = -1,
            })))
            .Should().BeEquivalentTo([
                ("title", "too_long"), ("level", "too_long"), ("durationSec", "out_of_range"), ("completionPercent", "out_of_range"),
                ("completionMinSec", "out_of_range"), ("offlineSizeBytes", "out_of_range")]);

    [Fact]
    public async Task Save_version_codes_must_not_be_empty_or_repeated_ignoring_case()
        => (await ErrorsOf(new SaveVersionCommand(Guid.NewGuid(), 1, Draft() with { Tags = ["sen", "", "SEN"] })))
            .Should().Equal(("tags[1]", "required"), ("tags[2]", "duplicate_value"));

    [Fact]
    public async Task Save_version_codes_must_have_the_code_format()
        => (await ErrorsOf(new SaveVersionCommand(Guid.NewGuid(), 1, Draft() with
            {
                Experiences = ["Mental"], Tags = ["dobry", "Zły Tag"], Persons = [new PersonRef("Anna Nowak", "author")],
            })))
            .Should().Equal(("experiences[0]", "invalid_value"), ("tags[1]", "invalid_value"), ("persons[0].personCode", "invalid_value"));

    [Fact]
    public async Task Save_version_reports_a_list_over_the_limit_once()
        => (await ErrorsOf(new SaveVersionCommand(Guid.NewGuid(), 1, Draft() with { Experiences = [.. Enumerable.Repeat("", 101)] })))
            .Should().Equal(("experiences", "too_large"));

    [Fact]
    public async Task Person_refs_need_a_code_and_a_role_and_must_not_repeat()
        => (await ErrorsOf(new SaveVersionCommand(Guid.NewGuid(), 1, Draft() with
            {
                Persons = [new PersonRef("", "boss"), new PersonRef("anna", "author"), new PersonRef("ANNA", "author"), new PersonRef("anna", "reviewer")],
            })))
            .Should().BeEquivalentTo([("persons[0].personCode", "required"), ("persons[0].role", "invalid_value"), ("persons[2]", "duplicate_value")]);

    [Fact]
    public async Task Sources_need_a_code_and_text_and_a_repeated_code_is_reported_on_the_code()
        => (await ErrorsOf(new SaveVersionCommand(Guid.NewGuid(), 1, Draft() with
            {
                Sources = [new SourceItem("z1", "Książka", null, null), new SourceItem("Z1", "Inna", null, null), new SourceItem("", "", new string('u', 2001), null)],
            })))
            .Should().BeEquivalentTo([("sources[1].code", "duplicate_value"), ("sources[2].code", "required"), ("sources[2].text", "required"), ("sources[2].url", "too_long")]);

    [Fact]
    public async Task Follow_ups_are_checked_field_by_field_and_only_a_quiz_may_be_required()
        => (await ErrorsOf(new SaveVersionCommand(Guid.NewGuid(), 1, Draft() with
            {
                FollowUps = [new FollowUpItem("tool", "zły", null, "boss", true), new FollowUpItem("quiz", Quiz, null, null, true), new FollowUpItem("quiz", Quiz, null, null, false)],
            })))
            .Should().BeEquivalentTo([
                ("followUps[0].code", "invalid_code"), ("followUps[0].role", "invalid_value"), ("followUps[0].requiredForCompletion", "not_allowed"),
                ("followUps[2]", "duplicate_value")]);

    [Fact]
    public async Task Required_quiz_codes_must_be_base62()
        => (await ErrorsOf(new SaveVersionCommand(Guid.NewGuid(), 1, Draft() with { RequiredQuizCodes = [Quiz, "zły"] })))
            .Should().Equal(("requiredQuizCodes[1]", "invalid_code"));

    [Fact]
    public async Task Save_course_version_checks_titles_limits_and_a_content_once_per_course()
    {
        var lesson = Guid.NewGuid();

        (await ErrorsOf(new SaveCourseVersionCommand(Guid.NewGuid(), 1, new SaveCourseVersionInput("", null, null, null, null, null, false, "Wstęp.", ["m", "M"], [],
                [new CourseModuleItem("", [lesson]), new CourseModuleItem("M2", [Guid.NewGuid(), lesson])]))))
            .Should().BeEquivalentTo([("title", "required"), ("experiences[1]", "duplicate_value"), ("modules[0].title", "required"), ("modules[1].lessons[1]", "duplicate_lesson")]);
        (await ErrorsOf(new SaveCourseVersionCommand(Guid.NewGuid(), 1, new SaveCourseVersionInput("K", null, null, null, null, null, false, "Wstęp.", [], [],
                [.. Enumerable.Range(0, 51).Select(i => new CourseModuleItem($"M{i}", []))]))))
            .Should().Equal(("modules", "too_large"));
    }

    [Fact]
    public async Task Workflow_comments_are_limited_after_trimming()
    {
        var tooLong = new string('x', 2001);
        var id = _app.Draft(_app.Content()).Id.Value;
        IRequest<Result<WrittenVersion>>[] commands =
        [
            new TransitionVersionCommand(id, "submit", tooLong), new TransitionVersionCommand(id, "approve", tooLong),
            new TransitionVersionCommand(id, "reject", tooLong), new TransitionVersionCommand(id, "send_back", tooLong),
            new TransitionVersionCommand(id, "publish", tooLong),
            new TransitionVersionCommand(id, "withdraw", tooLong),
        ];

        foreach (var command in commands)
        {
            (await ErrorsOf(command)).Should().Equal(("comment", "too_long"));
        }
    }

    [Fact]
    public async Task A_transition_needs_a_known_action()
    {
        (await ErrorsOf(new TransitionVersionCommand(Guid.NewGuid(), "gotowe", null))).Should().Equal(("action", "invalid_value"));
        (await ErrorsOf(new TransitionVersionCommand(Guid.NewGuid(), null, null))).Should().Equal(("action", "invalid_value"));
        (await ErrorsOf(new TransitionCourseVersionCommand(Guid.NewGuid(), "gotowe", null))).Should().Equal(("action", "invalid_value"));
    }

    [Fact]
    public async Task Dictionary_upserts_check_codes_names_and_formats()
    {
        (await ErrorsOf(new UpsertTagCommand("Zły", "pl", new TagInput(" ")))).Should().Equal(("code", "invalid_value"));
        (await ErrorsOf(new UpsertTagCommand("sen", "pl", new TagInput(" ")))).Should().Equal(("name", "required"));
        (await ErrorsOf(new UpsertPersonCommand("anna", "pl", new PersonInput("Anna", new string('t', 201), null, "zły"))))
            .Should().BeEquivalentTo([("title", "too_long"), ("photoMediaCode", "invalid_code")]);
        (await ErrorsOf(new UpsertTermCommand("sen", "pl", new TermInput("Sen", "")))).Should().Equal(("definition", "required"));
        (await ErrorsOf(new UpsertExperienceCommand("fizjo", new ExperienceInput(new string('n', 201))))).Should().Equal(("name", "too_long"));
        (await ErrorsOf(new UpsertLanguageCommand("de", new LanguageInput("Deutsch", "zła kolacja")))).Should().Equal(("collation", "invalid_value"));
    }
}
