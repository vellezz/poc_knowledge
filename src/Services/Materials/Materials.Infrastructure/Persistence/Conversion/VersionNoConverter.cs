using Materials.Domain.Common;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Materials.Infrastructure.Persistence.Conversion;

public sealed class VersionNoConverter()
    : ValueConverter<VersionNo, int>(no => no.Value, value => VersionNo.FromTrusted(value));
