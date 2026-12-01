namespace Materials.Catalog.Application.Features.Versions;

/// <summary>Osoba w podpisie wersji; <see cref="Role"/> to <c>author|reviewer</c>.</summary>
public sealed record PersonRef(string PersonCode, string Role);
