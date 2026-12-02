namespace Materials.Application.Features.Reading.SyncContents;

/// <summary>
/// Synchronizacja różnicowa: materiały widoczne teraz i opublikowane po tokenie, identyfikatory tych, które przestały
/// być widoczne, oraz token następnego wywołania (kontynuacja albo nowy punkt odniesienia).
/// </summary>
public sealed record SyncResult(IReadOnlyList<ContentSummary> Changed, IReadOnlyList<Guid> Removed, string Next);
