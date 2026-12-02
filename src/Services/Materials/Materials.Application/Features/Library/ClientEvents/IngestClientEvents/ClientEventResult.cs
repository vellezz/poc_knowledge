using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.ClientEvents;

namespace Materials.Application.Features.Library.ClientEvents.IngestClientEvents;

public sealed record ClientEventResult(Guid ClientEventId, string Status, string? Reason = null)
{
    public const string InvalidValue = "invalid_value";

    public const string UnknownType = "unknown_type";

    public static ClientEventResult Applied(Guid id) => new(id, ClientEventStatus.Applied);

    public static ClientEventResult Duplicate(Guid id) => new(id, ClientEventStatus.Duplicate);

    public static ClientEventResult Ignored(Guid id, string reason) => new(id, ClientEventStatus.Ignored, reason);

    public static ClientEventResult Refused(Guid id, Failure failure) => failure.Code switch
    {
        var code when code == ProcessedClientEventErrors.AlreadyApplied.Code => Duplicate(id),
        Failure.ValidationFailedCode => Ignored(id, InvalidValue),
        var code => Ignored(id, code),
    };
}
