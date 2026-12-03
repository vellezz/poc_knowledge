using Materials.Domain.Common;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Materials.Infrastructure.Persistence.Conversion;

public sealed class SlugConverter()
    : ValueConverter<Slug, string>(slug => slug.Value, value => Slug.FromTrusted(value));
