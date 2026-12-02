using System.Text.RegularExpressions;

namespace Materials.Domain.ContentVersions;

public static class ReferenceLineLocator
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);

    public static int? Find(string markdown, string kind, string code)
    {
        var escaped = Regex.Escape(code);
        var link = new Regex($@"\]\(\s*{Regex.Escape(kind)}:{escaped}(?=[\s)""])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, Timeout);
        var positions = new List<int>();
        if (link.Match(markdown) is { Success: true } linkMatch)
        {
            positions.Add(linkMatch.Index);
        }

        if (kind == "content")
        {
            var block = new Regex($@"^[ \t]*:::content\{{[^}}\n]*\bcode=(?:""{escaped}""|{escaped})(?=[\s}}])",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Multiline, Timeout);
            if (block.Match(markdown) is { Success: true } blockMatch)
            {
                positions.Add(blockMatch.Index);
            }
        }

        return positions.Count == 0 ? null : LineOf(markdown, positions.Min());
    }

    private static int LineOf(string text, int index)
    {
        var line = 1;
        for (var i = 0; i < index; i++)
        {
            if (text[i] == '\n')
            {
                line++;
            }
        }

        return line;
    }
}
