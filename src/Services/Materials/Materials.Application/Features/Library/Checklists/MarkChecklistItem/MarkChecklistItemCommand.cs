using Materials.Application.Features.Library.ClientEvents;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Checklists.MarkChecklistItem;

public sealed record MarkChecklistItemCommand(
    Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid ContentId, Guid VersionId, string BlockId, string ItemId, bool Done)
    : IClientEventCommand;
