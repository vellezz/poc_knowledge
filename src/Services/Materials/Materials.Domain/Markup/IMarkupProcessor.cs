namespace Materials.Domain.Markup;

/// <summary>
/// Port przetwarzania treści wersji (markdown z rozszerzeniami katalogu): walidacja składni, nadanie brakujących id,
/// model bloków (<c>BodyJson</c>), tekst do wyszukiwania i spisy odwołań oraz mediów. Implementacja (parser) należy do
/// infrastruktury; domena dostaje gotowy <see cref="MarkupResult"/>.
/// </summary>
public interface IMarkupProcessor
{
    MarkupResult Process(string markdown);
}
