using Materials.Domain.Codes;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Materials.Infrastructure.Persistence.Conversion;

public sealed class ExperienceCodeConverter()
    : ValueConverter<ExperienceCode, string>(code => code.Value, value => ExperienceCode.FromTrusted(value));
