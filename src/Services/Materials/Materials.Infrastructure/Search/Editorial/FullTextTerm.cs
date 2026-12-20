using System.Text;

namespace Materials.Infrastructure.Search.Editorial;

/// <summary>The words typed in the panel as a condition of CONTAINS: every word has to begin some word of the text.</summary>
internal static class FullTextTerm
{
    public static string? For(string text)
    {
        var words = new List<string>();
        var word = new StringBuilder();
        foreach (var sign in text)
        {
            if (char.IsLetterOrDigit(sign)) word.Append(sign);
            else Flush();
        }
        Flush();
        return words.Count == 0 ? null : string.Join(" AND ", words.Select(w => $"\"{w}*\""));

        void Flush()
        {
            if (word.Length > 0) words.Add(word.ToString());
            word.Clear();
        }
    }
}
