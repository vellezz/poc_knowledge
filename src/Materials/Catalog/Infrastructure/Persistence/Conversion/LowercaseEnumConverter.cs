using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Materials.Catalog.Infrastructure.Persistence.Conversion;

/// <summary>Zapisuje enum w bazie jako tekst małymi literami (<see cref="EnumText"/>).</summary>
public sealed class LowercaseEnumConverter<TEnum>()
    : ValueConverter<TEnum, string>(v => EnumText.ToText(v), s => EnumText.Parse<TEnum>(s))
    where TEnum : struct, Enum;
