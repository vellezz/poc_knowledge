namespace Materials.Catalog.Application.Courses;

/// <summary>Wynik udanego zapisu szkicu kursu: nowy <c>rowVersion</c> i nieaktualność (D7).</summary>
public sealed record CourseSaveResult(byte[] RowVersion, bool IsStale);
