using Materials.Domain.Common;

namespace Materials.Infrastructure.Persistence.Configurations;

internal static class EnumCheck
{
    // The list follows the enum, so a new member shows up as a pending model change instead of a constraint that silently refuses it.
    public static string In<TEnum>(string column)
        where TEnum : struct, Enum
        => $"[{column}] IN ({string.Join(", ", Enum.GetValues<TEnum>().Select(value => $"'{EnumText.ToText(value)}'"))})";
}
