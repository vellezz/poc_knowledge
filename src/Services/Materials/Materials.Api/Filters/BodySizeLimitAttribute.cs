using Microsoft.AspNetCore.Http.Metadata;

namespace Materials.Api.Filters;

[AttributeUsage(AttributeTargets.Method)]
public sealed class BodySizeLimitAttribute(long maxBytes) : Attribute, IRequestSizeLimitMetadata
{
    public long MaxBytes { get; } = maxBytes;

    long? IRequestSizeLimitMetadata.MaxRequestBodySize => MaxBytes;
}
