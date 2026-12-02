using FluentValidation;
using Materials.Domain.Library.Checklists;

namespace Materials.Application.Library.Features.Checklists.MarkChecklistItem;

/// <summary>Id bloku i pozycji: 1–200 znaków (markdown nie ogranicza ich długości, kolumny tak).</summary>
internal sealed class MarkChecklistItemValidator : AbstractValidator<MarkChecklistItem>
{
    public MarkChecklistItemValidator()
    {
        RuleFor(c => c.BlockId).NotEmpty().MaximumLength(ChecklistState.MaxIdLength);
        RuleFor(c => c.ItemId).NotEmpty().MaximumLength(ChecklistState.MaxIdLength);
    }
}
