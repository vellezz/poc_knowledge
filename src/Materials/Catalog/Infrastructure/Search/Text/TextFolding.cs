using System.Globalization;
using System.Text;

namespace Materials.Catalog.Infrastructure.Search.Text;

/// <summary>
/// Sprowadzenie tekstu do małych liter bez znaków diakrytycznych: polskie litery mapowane wprost (ą→a ć→c ę→e ł→l ń→n
/// ó→o ś→s ź→z ż→z; „ł” nie ma rozkładu Unicode), pozostałe znaki łączące usuwane po rozkładzie NFD.
/// </summary>
public static class TextFolding
{
    public static string Fold(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (c == 'ł')
            {
                builder.Append('l');
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
