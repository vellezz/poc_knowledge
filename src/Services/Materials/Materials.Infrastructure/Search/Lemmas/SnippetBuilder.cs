using System.Text;
using Materials.Infrastructure.Search.Text;

namespace Materials.Infrastructure.Search.Lemmas;

public static class SnippetBuilder
{
    private const string Ellipsis = "…";

    public static string? Build(string bodyText, IReadOnlyCollection<string> queryLemmas, ILemmatizer lemmatizer, int maxLength = 160)
    {
        var wanted = queryLemmas.Select(TextFolding.Fold).ToHashSet(StringComparer.Ordinal);
        if (wanted.Count == 0 || string.IsNullOrEmpty(bodyText))
        {
            return null;
        }

        foreach (var match in Words.Matches(bodyText))
        {
            var lemmas = lemmatizer.Lemmas(match.Value);
            var candidates = lemmas.Count > 0 ? lemmas : [match.Value];
            if (candidates.Any(c => wanted.Contains(TextFolding.Fold(c))))
            {
                return Window(bodyText, match.Index, match.Length, Math.Max(maxLength, match.Length));
            }
        }

        return null;
    }

    private static string Window(string text, int index, int length, int maxLength)
    {
        var start = Math.Max(0, index - ((maxLength - length) / 2));
        var end = Math.Min(text.Length, start + maxLength);
        start = Math.Max(0, Math.Min(start, end - maxLength));

        if (start > 0 && text[start - 1] != ' ' && text.IndexOf(' ', start, index - start) is var first and >= 0)
        {
            start = first + 1;
        }

        if (end < text.Length && text[end] != ' ' && text.LastIndexOf(' ', end - 1, end - (index + length)) is var last and >= 0)
        {
            end = last;
        }

        var builder = new StringBuilder();
        if (start > 0)
        {
            builder.Append(Ellipsis);
        }

        builder.Append(Html.Escape(text[start..index]))
            .Append("<em>").Append(Html.Escape(text.Substring(index, length))).Append("</em>")
            .Append(Html.Escape(text[(index + length)..end]));
        if (end < text.Length)
        {
            builder.Append(Ellipsis);
        }

        return builder.ToString().Trim();
    }
}
