using Markdig;
using Markdig.Extensions.EmphasisExtras;
using Markdig.Parsers;
using Markdig.Renderers;

namespace Materials.Catalog.Domain.Markup.Parsing;

/// <summary>
/// Wynik spike'a (Markdig 1.6.0): z gotowych rozszerzeń używamy pipe tables, task lists i strikethrough
/// (tylko po to, żeby <c>~~x~~</c> stało się węzłem i odpadło na białej liście). Rozszerzeń custom containers
/// i generic attributes nie używamy, bo:
/// <list type="bullet">
/// <item>generic attributes po cichu odrzuca id jednoznakowe i spoza ASCII (<c>{#a}</c>, <c>{#ą}</c>): nawias zostaje
/// w nazwie kontenera (<c>callout{#a</c>) albo w tekście nagłówka, bez żadnego sygnału błędu; klasy <c>.x</c>
/// przyjmuje bez słowa;</item>
/// <item>custom containers zamyka linią <c>:::</c> najbardziej zewnętrzny otwarty kontener, więc blok zagnieżdżony
/// zostawia po sobie nowy, pusty i niezamknięty kontener zamiast jednego błędu <c>nested_block</c>.</item>
/// </list>
/// Dlatego bloki <c>:::</c> parsuje własny <see cref="MarkupContainerParser"/>, a nawiasy <c>{…}</c>
/// <see cref="AttributeSyntax"/> — w linii otwierającej blok, przez hak <see cref="HeadingBlockParser.TryParseAttributes"/>
/// w nagłówkach <c>##</c> i przez <see cref="TrailingIdParser"/> w pozycjach listy do odhaczania i nagłówkach podkreślonych.
/// </summary>
internal static class MarkdownPipelineFactory
{
    public static MarkdownPipeline Pipeline { get; } = Create();

    private static MarkdownPipeline Create()
    {
        var builder = new MarkdownPipelineBuilder()
            .UsePipeTables()
            .UseTaskLists()
            .UseEmphasisExtras(EmphasisExtraOptions.Strikethrough);
        builder.Extensions.AddIfNotAlready<MarkupSyntaxExtension>();
        return builder.Build();
    }

    private sealed class MarkupSyntaxExtension : IMarkdownExtension
    {
        public void Setup(MarkdownPipelineBuilder pipeline)
        {
            pipeline.BlockParsers.Insert(0, new MarkupContainerParser());
            pipeline.BlockParsers.Find<HeadingBlockParser>()!.TryParseAttributes = TrailingAttributes.TryParseHeading;
            pipeline.InlineParsers.Insert(0, new TrailingIdParser());
            pipeline.InlineParsers.Add(new MalformedLinkParser());
        }

        public void Setup(MarkdownPipeline pipeline, IMarkdownRenderer renderer)
        {
        }
    }
}
