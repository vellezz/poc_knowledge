using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Domain.Contents;

/// <summary>Pozycja listy „co dalej”: rodzaj zewnętrzny, identyfikator zewnętrzny, etykieta, rola i wymaganie do ukończenia.</summary>
public sealed record FollowUpEntry(ReferenceKind Kind, Guid ExternalId, string? Label, ReferenceRole Role, bool RequiredForCompletion);
