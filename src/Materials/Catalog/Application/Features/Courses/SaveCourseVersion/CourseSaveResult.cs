namespace Materials.Catalog.Application.Features.Courses;

/// <summary>Wynik udanego zapisu szkicu kursu: nowy <c>rowVersion</c> i nieaktualność (D7).</summary>
public sealed record CourseSaveResult(byte[] RowVersion, bool IsStale);
