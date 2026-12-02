using Materials.Domain.Codes;

namespace Materials.Infrastructure.Features.Common;

internal static class LanguageFilter
{
    public static LanguageCode? Parse(string text) => LanguageCode.Create(text).TryGetValue(out var code, out _) ? code : null;
}
