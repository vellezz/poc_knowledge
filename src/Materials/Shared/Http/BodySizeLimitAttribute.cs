using Microsoft.AspNetCore.Http.Metadata;

namespace Materials.Shared.Http;

/// <summary>Limit rozmiaru ciała żądania dla akcji (metadane czytane przez <see cref="BodySizeLimits.UseBodySizeLimits"/>).</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class BodySizeLimitAttribute(long maxBytes) : Attribute, IRequestSizeLimitMetadata
{
    public long MaxBytes { get; } = maxBytes;

    long? IRequestSizeLimitMetadata.MaxRequestBodySize => MaxBytes;
}
