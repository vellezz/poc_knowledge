using System.ComponentModel.DataAnnotations;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

public sealed record PersonRef([property: Required] string PersonCode, [property: Required] string Role);
