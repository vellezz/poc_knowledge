namespace Materials.Api.Requests;

/// <summary>Ciało tworzenia materiału.</summary>
/// <param name="Type">Typ materiału.</param>
public sealed record CreateContentRequest(string? Type);
