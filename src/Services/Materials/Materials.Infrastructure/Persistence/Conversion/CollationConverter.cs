using Materials.Domain.Languages;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Materials.Infrastructure.Persistence.Conversion;

public sealed class CollationConverter()
    : ValueConverter<Collation, string>(collation => collation.Value, value => Collation.FromTrusted(value));
