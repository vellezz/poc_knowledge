using Materials.Domain.Common;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Materials.Infrastructure.Persistence.Conversion;

public sealed class LowercaseEnumConverter<TEnum>()
    : ValueConverter<TEnum, string>(v => EnumText.ToText(v), s => EnumText.Parse<TEnum>(s))
    where TEnum : struct, Enum;
