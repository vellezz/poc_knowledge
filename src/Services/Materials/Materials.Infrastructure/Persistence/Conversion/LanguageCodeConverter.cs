using Materials.Domain.Codes;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Materials.Infrastructure.Persistence.Conversion;

/// <summary><see cref="LanguageCode"/> &lt;-&gt; the code text in its column (schema unchanged).</summary>
public sealed class LanguageCodeConverter()
    : ValueConverter<LanguageCode, string>(code => code.Value, value => LanguageCode.FromTrusted(value));
