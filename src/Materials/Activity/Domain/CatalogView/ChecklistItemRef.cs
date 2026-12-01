namespace Materials.Activity.Domain.CatalogView;

/// <summary>Pozycja listy do odhaczania: id bloku <c>checklist</c> i id pozycji (własny rekord, bez referencji do Markup).</summary>
public sealed record ChecklistItemRef(string BlockId, string ItemId);
