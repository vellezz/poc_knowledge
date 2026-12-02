using FluentValidation;
using Materials.Domain.Library.Checklists;

namespace Materials.Application.Features.Library.Checklists.MarkChecklistItem;

internal sealed class MarkChecklistItemValidator : AbstractValidator<MarkChecklistItemCommand>
{
    public MarkChecklistItemValidator()
    {
        RuleFor(c => c.BlockId).NotEmpty().MaximumLength(ChecklistState.MaxIdLength);
        RuleFor(c => c.ItemId).NotEmpty().MaximumLength(ChecklistState.MaxIdLength);
    }
}
