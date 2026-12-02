using Materials.Domain.Codes;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Materials.Infrastructure.Persistence.Conversion;

public sealed class LanguageCodeConverter()
    : ValueConverter<LanguageCode, string>(code => code.Value, value => LanguageCode.FromTrusted(value));
