using Materials.Domain.ContentVersions;

namespace Materials.Domain.Contents;

public sealed record ContentDuplicate(Content Content, ContentVersion Draft);
