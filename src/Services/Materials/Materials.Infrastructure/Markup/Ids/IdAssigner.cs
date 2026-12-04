using System.Text;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Materials.Domain.Markup;
using Materials.Infrastructure.Markup.Parsing;

namespace Materials.Infrastructure.Markup.Ids;

internal sealed class IdAssignment(string markdown, IReadOnlyDictionary<MarkdownObject, string> ids)
{
    public string Markdown { get; } = markdown;

    public string IdOf(MarkdownObject node) => ids[node];
}

internal static class IdAssigner
{
    private const string HeadingPrefix = "h";
    private const string BlockPrefix = "b";
    private const string ChecklistItemPrefix = "i";

    public static IdAssignment Assign(string source, MarkdownDocument document)
    {
        var walk = new Walk(source);
        walk.Collect(document);

        if (walk.Missing.Count == 0)
        {
            return new IdAssignment(source, walk.Ids);
        }

        var used = new HashSet<string>(walk.Ids.Values, StringComparer.OrdinalIgnoreCase);
        var next = new Dictionary<string, int>(StringComparer.Ordinal);
        var insertions = new List<(int Position, string Text)>(walk.Missing.Count);
        foreach (var (node, prefix, insertion) in walk.Missing)
        {
            var id = NextFree(prefix, used, next);
            walk.Ids[node] = id;
            insertions.Add((insertion.Position, insertion.Format(id)));
            if (insertion.EscapeAt >= 0)
            {
                insertions.Add((insertion.EscapeAt, "\\"));
            }
        }

        return new IdAssignment(Insert(source, insertions), walk.Ids);
    }

    private static string NextFree(string prefix, HashSet<string> used, Dictionary<string, int> next)
    {
        var n = next.GetValueOrDefault(prefix, 1);
        while (!used.Add(prefix + n))
        {
            n++;
        }

        next[prefix] = n + 1;
        return prefix + n;
    }

    private static string Insert(string source, List<(int Position, string Text)> insertions)
    {
        var builder = new StringBuilder(source.Length + insertions.Sum(i => i.Text.Length));
        var copied = 0;
        foreach (var (position, text) in insertions.OrderBy(i => i.Position))
        {
            builder.Append(source, copied, position - copied).Append(text);
            copied = position;
        }

        return builder.Append(source, copied, source.Length - copied).ToString();
    }

    private readonly record struct Insertion(int Position, Func<string, string> Format, int EscapeAt = -1);

    private sealed class Walk(string source)
    {
        public Dictionary<MarkdownObject, string> Ids { get; } = new(ReferenceEqualityComparer.Instance);

        public List<(MarkdownObject Node, string Prefix, Insertion Insertion)> Missing { get; } = [];

        public void Collect(ContainerBlock parent)
        {
            foreach (var block in parent)
            {
                switch (block)
                {
                    case MarkupContainer container:
                        Visit(container, container.Attributes.Id, BlockPrefix, () => ForContainer(container));
                        break;
                    case HeadingBlock heading:
                        Visit(heading, heading.GetMarkupAttributes()?.Id, HeadingPrefix, () => ForHeading(heading));
                        break;
                    case ParagraphBlock paragraph when IsChecklistItem(paragraph):
                        Visit(paragraph, paragraph.GetMarkupAttributes()?.Id, ChecklistItemPrefix,
                            () => AtContentEnd(paragraph.Span.End + 1, paragraph.Span.Start));
                        break;
                }

                if (block is ContainerBlock children)
                {
                    Collect(children);
                }
            }
        }

        private void Visit(MarkdownObject node, string? id, string prefix, Func<Insertion> insertion)
        {
            if (id is not null)
            {
                Ids[node] = id;
            }
            else
            {
                Missing.Add((node, prefix, insertion()));
            }
        }

        private static bool IsChecklistItem(ParagraphBlock paragraph) =>
            paragraph.Inline?.FirstChild is TaskList
            && paragraph.Parent is ListItemBlock { Parent: ListBlock { Parent: MarkupContainer } };

        private Insertion ForContainer(MarkupContainer container)
        {
            if (container.AttributesStart < 0)
            {
                return new(container.NameEnd, id => $"{{#{id}}}");
            }

            var afterBrace = container.AttributesStart + 1;
            var separator = afterBrace < source.Length && source[afterBrace] is '}' or ' ' or '\t' ? "" : " ";
            return new(afterBrace, id => $"#{id}{separator}");
        }

        private Insertion ForHeading(HeadingBlock heading)
        {
            if (heading.IsSetext)
            {
                return AtContentEnd(source.LastIndexOf('\n', heading.Span.End), heading.Span.Start);
            }

            var lineEnd = source.IndexOfAny(['\r', '\n'], heading.Span.Start);
            return AtContentEnd(lineEnd < 0 ? source.Length : lineEnd, heading.Span.Start);
        }

        private Insertion AtContentEnd(int end, int start)
        {
            var position = Math.Min(end, source.Length);
            while (position > start && char.IsWhiteSpace(source[position - 1]))
            {
                position--;
            }

            return new(position, id => $" {{#{id}}}", BareListMarkerEscape(position));
        }

        private int BareListMarkerEscape(int contentEnd)
        {
            var lineStart = contentEnd == 0 ? 0 : source.LastIndexOf('\n', contentEnd - 1) + 1;
            var markerStart = lineStart;
            while (markerStart < contentEnd && source[markerStart] is ' ' or '\t')
            {
                markerStart++;
            }

            var marker = source.AsSpan(markerStart, contentEnd - markerStart);
            if (marker is ['*' or '+' or '-'])
            {
                return markerStart;
            }

            var digits = marker.IndexOfAnyExceptInRange('0', '9');
            return digits > 0 && digits == marker.Length - 1 && marker[^1] is '.' or ')' ? contentEnd - 1 : -1;
        }
    }
}
