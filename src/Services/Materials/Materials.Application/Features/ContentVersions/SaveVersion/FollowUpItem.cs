using System.ComponentModel.DataAnnotations;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

public sealed record FollowUpItem([property: Required] string Kind, [property: Required] string Code, string? Label, string? Role, bool RequiredForCompletion);
