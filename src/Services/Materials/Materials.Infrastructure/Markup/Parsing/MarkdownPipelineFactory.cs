using Markdig;
using Markdig.Extensions.EmphasisExtras;
using Markdig.Parsers;
using Markdig.Renderers;

namespace Materials.Infrastructure.Markup.Parsing;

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
