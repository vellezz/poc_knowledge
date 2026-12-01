namespace Materials.Catalog.Application.Features.Workflow;

/// <summary>Wynik przejścia: nowy stan, <c>PublishedAt</c> i <c>rowVersion</c> wersji.</summary>
public sealed record TransitionResult(Guid VersionId, string State, DateTimeOffset? PublishedAt, string RowVersion);
