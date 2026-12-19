using Media.Domain;

namespace Media.Application.Features;

public sealed record MediaSummary(string Code, string Kind, string ContentType, long SizeBytes, string Status)
{
    public static MediaSummary Of(MediaFile file) 
        => new(file.Code.Value, MediaKindNames.Of(file.Kind), file.ContentType.Value, file.SizeBytes, MediaStatusNames.Of(file));
}
