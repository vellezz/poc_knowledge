using Materials.Domain.Markup;
using Materials.Infrastructure.Markup.Model;

namespace Materials.Infrastructure.Markup.Output;

/// <summary>
/// Czysty tekst do wyszukiwania (<c>BodyText</c>): bloki w kolejności dokumentu, rozdzielone jednym <c>\n</c>.
/// Wchodzą nagłówki, akapity, listy, cytaty, komórki tabel, treść bloków specjalnych, podpisy obrazów, pola
/// <c>title</c> i <c>label</c>; nie wchodzą id, nazwy bloków i pól, kody, adresy ani warianty.
/// </summary>
internal static class BodyTextWriter
{
    public static string Write(IEnumerable<Block> blocks) =>
        string.Join("\n", blocks.Select(FallbackText.ForSearch).Where(text => !string.IsNullOrWhiteSpace(text)));
}
