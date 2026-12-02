namespace Materials.Application.Features.Contents;

public sealed record ContentListVersion(Guid Id, string Language, int VersionNo, string State, string Title);
