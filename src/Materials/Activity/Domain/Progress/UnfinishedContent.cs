namespace Materials.Activity.Domain.Progress;

/// <summary>Nieukończony materiał użytkownika z wersją najpóźniejszego zastosowanego zdarzenia.</summary>
public sealed record UnfinishedContent(Guid ContentId, Guid LastVersionId);
