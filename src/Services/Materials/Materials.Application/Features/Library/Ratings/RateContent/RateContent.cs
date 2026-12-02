using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.Codes;

namespace Materials.Application.Features.Library.Ratings.RateContent;

/// <summary>
/// Zdarzenie klienta <c>rating</c>: ocena materiału jako całości (1–5, wspólna dla języków). Wysyła je partia
/// (<c>IngestClientEvents</c>); <paramref name="OccurredAt"/> to czas klienta przycięty do czasu serwera.
/// </summary>
[RequiresScope(MaterialsScopes.Activity)]
public sealed record RateContent(Guid ClientEventId, DateTimeOffset OccurredAt, ExperienceCode Experience, Guid ContentId, int Rating)
    : ICommand, IRerunnableCommand;
