using Materials.Application.Features.Library.Checklists.MarkChecklistItem;

namespace Materials.Application.Tests.Validation;

public class LibraryValidatorTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("l1", "i1", true)]
    [InlineData("", "i1", false)]
    [InlineData("l1", "", false)]
    public void Checklist_ids_must_not_be_empty(string blockId, string itemId, bool valid)
        => new MarkChecklistItemValidator().Validate(new MarkChecklistItemCommand(Guid.NewGuid(), At, Exp("mental"), Guid.NewGuid(), Guid.NewGuid(), blockId, itemId, true))
            .IsValid.Should().Be(valid);

    [Theory]
    [InlineData(200, true)]
    [InlineData(201, false)]
    public void Checklist_ids_have_at_most_200_characters(int length, bool valid)
    {
        var validator = new MarkChecklistItemValidator();

        validator.Validate(new MarkChecklistItemCommand(Guid.NewGuid(), At, Exp("mental"), Guid.NewGuid(), Guid.NewGuid(), new string('b', length), "i", true))
            .IsValid.Should().Be(valid);
        validator.Validate(new MarkChecklistItemCommand(Guid.NewGuid(), At, Exp("mental"), Guid.NewGuid(), Guid.NewGuid(), "b", new string('i', length), true))
            .IsValid.Should().Be(valid);
    }
}
