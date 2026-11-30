using AwesomeAssertions;
using Markdig;
using Markdig.Syntax;
using Materials.Markup.Parsing;
using Xunit;

namespace Materials.Markup.Tests;

public class MarkdownPipelineFactoryTests
{
    private static MarkdownDocument Parse(string markdown) => Markdown.Parse(markdown, MarkdownPipelineFactory.Pipeline);

    [Fact]
    public void Special_block_opening_line_gives_name_id_and_quoted_fields()
    {
        var document = Parse(ValidationTests.ReadSample());

        var stat = document.Descendants<MarkupContainer>().Single(c => c.Name == "stat");

        stat.Attributes.Id.Should().Be("st1");
        stat.Attributes.Fields.Should().Equal(
            new KeyValuePair<string, string>("value", "7–9 h"),
            new KeyValuePair<string, string>("label", "snu na dobę zaleca się dorosłym"));
        stat.IsClosed.Should().BeTrue();
    }

    [Fact]
    public void One_character_ids_are_parsed_on_blocks_and_headings()
    {
        var document = Parse("## A {#a}\n\n:::callout{#b variant=info}\nx\n:::");

        document.Descendants<HeadingBlock>().Single().GetMarkupAttributes()!.Id.Should().Be("a");
        document.Descendants<MarkupContainer>().Single().Attributes.Id.Should().Be("b");
    }

    [Fact]
    public void Closing_fence_closes_the_innermost_open_block()
    {
        var document = Parse(":::expandable{#x title=T}\n:::callout{#c variant=info}\ny\n:::\n:::\n\npo");

        document.Should().HaveCount(2, "akapit „po” jest poza blokiem, a zamknięcia nie otwierają nowego kontenera");
        var outer = document[0].Should().BeOfType<MarkupContainer>().Subject;
        outer.IsClosed.Should().BeTrue();
        outer.Should().ContainSingle().Which.Should().BeOfType<MarkupContainer>().Which.IsClosed.Should().BeTrue();
        document[1].Should().BeOfType<ParagraphBlock>();
    }
}
