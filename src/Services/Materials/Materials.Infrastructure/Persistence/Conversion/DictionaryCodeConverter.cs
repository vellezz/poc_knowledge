using Materials.Domain.Codes;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Materials.Infrastructure.Persistence.Conversion;

public sealed class DictionaryCodeConverter()
    : ValueConverter<DictionaryCode, string>(code => code.Value, value => DictionaryCode.FromTrusted(value));
