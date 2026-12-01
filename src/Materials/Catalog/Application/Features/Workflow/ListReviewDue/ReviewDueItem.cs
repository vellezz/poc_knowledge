namespace Materials.Catalog.Application.Features.Workflow;

public sealed record ReviewDueItem(Guid ContentId, string Slug, Guid VersionId, string Language, string Title, DateOnly ReviewDueAt);
