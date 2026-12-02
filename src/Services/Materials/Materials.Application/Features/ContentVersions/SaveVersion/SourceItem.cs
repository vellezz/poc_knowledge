using System.ComponentModel.DataAnnotations;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

public sealed record SourceItem([property: Required] string Code, [property: Required] string Text, string? Url, string? Doi);
