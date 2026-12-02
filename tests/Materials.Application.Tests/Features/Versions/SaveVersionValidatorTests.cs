using Materials.Application.Features.Versions;
using Materials.Domain.Markup;

namespace Materials.Application.Tests.Features.Versions;

public class SaveVersionValidatorTests
{
    private static readonly string Quiz = ExternalId.Format(Guid.Parse("7a38d5f0-c6b1-4e92-93a4-2d5f80e7b19c"));

    private static SaveVersionCommand Command(string title = "Tytuł") => new(
        title, null, null, null, null, null, false, 90, null, null, false, null, "Treść.", ["mental"], ["sen"], [], [], [], []);

    private static IReadOnlyList<(string Field, string Code)> Errors(SaveVersionCommand command)
        => [.. new SaveVersionValidator().Validate(new SaveVersion(Guid.NewGuid(), [1], command)).Errors.Select(e => (e.PropertyName, e.ErrorCode))];

    [Fact]
    public void A_valid_command_passes() => Errors(Command()).Should().BeEmpty();

    [Theory]
    [InlineData("", "required")]
    [InlineData("   ", "required")]
    public void The_title_is_required(string title, string code) => Errors(Command(title)).Should().Equal(("title", code));

    [Fact]
    public void The_title_is_limited() => Errors(Command(new string('x', 301))).Should().Equal(("title", "too_long"));

    [Fact]
    public void Codes_must_not_be_empty_or_repeated_ignoring_case()
        => Errors(Command() with { Tags = ["sen", "", "SEN"] }).Should().Equal(("tags[1]", "required"), ("tags[2]", "duplicate_value"));

    [Fact]
    public void A_list_over_the_limit_is_reported_once_and_not_checked_item_by_item()
        => Errors(Command() with { Experiences = [.. Enumerable.Repeat("", 101)] }).Should().Equal(("experiences", "too_large"));

    [Fact]
    public void Follow_ups_are_checked_field_by_field_and_only_a_quiz_may_be_required()
        => Errors(Command() with { FollowUps = [new FollowUpItem("tool", "zły", null, "boss", true), new FollowUpItem("quiz", Quiz, null, null, true), new FollowUpItem("quiz", Quiz, null, null, false)] })
            .Should().Equal(
                ("followUps[0].code", "invalid_code"), ("followUps[0].role", "invalid_value"), ("followUps[0].requiredForCompletion", "not_allowed"),
                ("followUps[2]", "duplicate_value"));

    [Fact]
    public void Completion_threshold_out_of_range_is_reported_on_its_field()
        => Errors(Command() with { CompletionPercent = 101, CompletionMinSec = -1 })
            .Should().BeEquivalentTo([("completionPercent", "out_of_range"), ("completionMinSec", "out_of_range")]);
}
