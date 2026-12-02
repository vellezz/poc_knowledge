using Materials.Domain.Codes;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Materials.Infrastructure.Persistence.Conversion;

/// <summary><see cref="ExperienceCode"/> &lt;-&gt; the code text in its column (schema unchanged).</summary>
public sealed class ExperienceCodeConverter()
    : ValueConverter<ExperienceCode, string>(code => code.Value, value => ExperienceCode.FromTrusted(value));
