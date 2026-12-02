using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Checklists.MarkChecklistItem;

[RequiresScope(MaterialsScopes.Activity)]
public sealed record MarkChecklistItem(
    Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid ContentId, Guid VersionId, string BlockId, string ItemId, bool Done)
    : ICommand, IRerunnableCommand;
