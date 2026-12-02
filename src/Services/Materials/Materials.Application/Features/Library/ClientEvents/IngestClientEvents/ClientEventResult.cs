using Materials.Domain.BuildingBlocks;
using Materials.Domain.Library.ClientEvents;

namespace Materials.Application.Features.Library.ClientEvents.IngestClientEvents;

/// <summary>Wynik jednego zdarzenia partii: <see cref="Status"/> z <see cref="ClientEventStatus"/>, <see cref="Reason"/> tylko dla <c>ignored</c>.</summary>
public sealed record ClientEventResult(Guid ClientEventId, string Status, string? Reason = null)
{
    /// <summary>Brak pola wymaganego przez typ albo wartość spoza zakresu.</summary>
    public const string InvalidValue = "invalid_value";

    /// <summary>Typ zdarzenia, którego serwis nie zna.</summary>
    public const string UnknownType = "unknown_type";

    public static ClientEventResult Applied(Guid id) => new(id, ClientEventStatus.Applied);

    public static ClientEventResult Duplicate(Guid id) => new(id, ClientEventStatus.Duplicate);

    public static ClientEventResult Ignored(Guid id, string reason) => new(id, ClientEventStatus.Ignored, reason);

    /// <summary>
    /// Zdarzenie, którego komenda odmówiła: już zastosowane to <c>duplicate</c>, odrzucone przez walidator to
    /// <c>invalid_value</c>, każda inna porażka — <c>ignored</c> z jej kodem jako powodem.
    /// </summary>
    public static ClientEventResult Refused(Guid id, Failure failure) => failure.Code switch
    {
        var code when code == ProcessedClientEventErrors.AlreadyApplied.Code => Duplicate(id),
        Failure.ValidationFailedCode => Ignored(id, InvalidValue),
        var code => Ignored(id, code),
    };
}
