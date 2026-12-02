using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Checklists.MarkChecklistItem;

public sealed record MarkChecklistItem(
    Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid ContentId, Guid VersionId, string BlockId, string ItemId, bool Done)
    : ICommand;
