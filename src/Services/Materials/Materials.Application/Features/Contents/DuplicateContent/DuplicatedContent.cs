namespace Materials.Application.Features.Contents.DuplicateContent;

/// <summary>Nowy materiał i jego pierwszy szkic.</summary>
/// <param name="ContentId">Identyfikator nowego materiału.</param>
/// <param name="VersionId">Identyfikator szkicu w nowym materiale.</param>
public sealed record DuplicatedContent(Guid ContentId, Guid VersionId);
