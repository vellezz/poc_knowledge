using Materials.Application.Features.Library.Checklists.MarkChecklistItem;
using Materials.Application.Features.Library.Progress.RecordProgress;
using Materials.Application.Features.Library.Ratings.RateContent;

namespace Materials.Application.Tests.Validation;

/// <summary>Walidatory komend zdarzeń klienta: zakresy wartości (porażka walidacji to w partii <c>invalid_value</c>).</summary>
public class LibraryValidatorTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private static RecordProgress Progress(int? percent = null, int? position = null, int? delta = null)
        => new(Guid.NewGuid(), At, Exp("mental"), Guid.NewGuid(), Guid.NewGuid(), percent, position, delta);

    [Fact]
    public void Progress_accepts_missing_values_and_the_boundaries()
    {
        var validator = new RecordProgressValidator();

        validator.Validate(Progress()).IsValid.Should().BeTrue();
        validator.Validate(Progress(0, 0, 0)).IsValid.Should().BeTrue();
        validator.Validate(Progress(100, int.MaxValue, 86_400)).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(-1, null, null)]
    [InlineData(101, null, null)]
    [InlineData(null, -1, null)]
    [InlineData(null, null, -1)]
    [InlineData(null, null, 86_401)]
    public void Progress_rejects_values_out_of_range(int? percent, int? position, int? delta)
        => new RecordProgressValidator().Validate(Progress(percent, position, delta)).IsValid.Should().BeFalse();

    [Theory]
    [InlineData("l1", "i1", true)]
    [InlineData("", "i1", false)]
    [InlineData("l1", "", false)]
    public void Checklist_ids_must_not_be_empty(string blockId, string itemId, bool valid)
        => new MarkChecklistItemValidator().Validate(new MarkChecklistItem(Guid.NewGuid(), At, Exp("mental"), Guid.NewGuid(), Guid.NewGuid(), blockId, itemId, true))
            .IsValid.Should().Be(valid);

    [Theory]
    [InlineData(200, true)]
    [InlineData(201, false)]
    public void Checklist_ids_have_at_most_200_characters(int length, bool valid)
    {
        var validator = new MarkChecklistItemValidator();

        validator.Validate(new MarkChecklistItem(Guid.NewGuid(), At, Exp("mental"), Guid.NewGuid(), Guid.NewGuid(), new string('b', length), "i", true))
            .IsValid.Should().Be(valid);
        validator.Validate(new MarkChecklistItem(Guid.NewGuid(), At, Exp("mental"), Guid.NewGuid(), Guid.NewGuid(), "b", new string('i', length), true))
            .IsValid.Should().Be(valid);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void A_rating_is_one_to_five(int rating, bool valid)
        => new RateContentValidator().Validate(new RateContent(Guid.NewGuid(), At, Exp("mental"), Guid.NewGuid(), rating)).IsValid.Should().Be(valid);
}
