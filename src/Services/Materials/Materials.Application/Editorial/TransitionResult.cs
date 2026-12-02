namespace Materials.Application.Editorial;

/// <summary>Wynik operacji obiegu: nowy stan, <c>PublishedAt</c> i <c>rowVersion</c> wersji.</summary>
public sealed record TransitionResult(Guid VersionId, string State, DateTimeOffset? PublishedAt, string RowVersion);
