namespace Materials.Catalog.Application.Availability;

/// <summary>Pozycja listy do odhaczania: id bloku <c>checklist</c> i id pozycji.</summary>
public sealed record AvailableChecklistItem(string BlockId, string ItemId);
