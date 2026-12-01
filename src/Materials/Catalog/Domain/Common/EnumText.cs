using System.Collections.Frozen;

namespace Materials.Catalog.Domain.Common;

/// <summary>Zapis enumów jako małe litery z podkreślnikami (<c>InReview</c> to <c>in_review</c>).</summary>
public static class EnumText
{
    public static string ToText<TEnum>(TEnum value) where TEnum : struct, Enum
        => Map<TEnum>.ToText[value];

    public static TEnum Parse<TEnum>(string text) where TEnum : struct, Enum
        => Map<TEnum>.FromText.TryGetValue(text, out var value)
            ? value
            : throw new InvalidOperationException($"Nieznana wartość '{text}' dla {typeof(TEnum).Name}.");

    public static bool TryParse<TEnum>(string? text, out TEnum value) where TEnum : struct, Enum
    {
        value = default;
        return text is not null && Map<TEnum>.FromText.TryGetValue(text, out value);
    }

    private static string Snake(string name)
    {
        var chars = new List<char>(name.Length + 2);
        for (var i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]))
                chars.Add('_');
            chars.Add(char.ToLowerInvariant(name[i]));
        }
        return new string(chars.ToArray());
    }

    private static class Map<TEnum> where TEnum : struct, Enum
    {
        public static readonly FrozenDictionary<TEnum, string> ToText =
            Enum.GetValues<TEnum>().ToFrozenDictionary(v => v, v => Snake(v.ToString()));

        public static readonly FrozenDictionary<string, TEnum> FromText =
            Enum.GetValues<TEnum>().ToFrozenDictionary(v => Snake(v.ToString()), v => v);
    }
}
