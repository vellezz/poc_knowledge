namespace Materials.Api.Controllers.Editorial;

/// <summary>Ciało operacji obiegu wersji materiału.</summary>
/// <param name="Comment">Opcjonalny komentarz do dziennika obiegu (do 2000 znaków).</param>
public sealed record WorkflowRequest(string? Comment);
