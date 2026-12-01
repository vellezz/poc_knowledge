namespace Materials.Catalog.Api.Editorial;

/// <summary>Ciało tworzenia wersji kursu.</summary>
/// <param name="Language">Kod języka wersji.</param>
/// <param name="FromVersionId">Wersja, którą kopiuje nowa wersja (opcjonalnie).</param>
public sealed record CreateCourseVersionRequest(string? Language, Guid? FromVersionId);
