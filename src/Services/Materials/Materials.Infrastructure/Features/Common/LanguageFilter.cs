using Materials.Domain.Codes;

namespace Materials.Infrastructure.Features.Common;

/// <summary>Optional language filter of the panel lists, given as query text.</summary>
internal static class LanguageFilter
{
    /// <summary>
    /// Code of the filter text. Malformed text gives <c>null</c>: it cannot name a dictionary language, so comparing a row
    /// with it matches nothing (the filter is present, the result is empty).
    /// </summary>
    public static LanguageCode? Parse(string text) => LanguageCode.Create(text).TryGetValue(out var code, out _) ? code : null;
}
