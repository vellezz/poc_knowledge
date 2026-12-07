using Materials.Domain.Markup;
using Materials.Domain.Tests.Markup;
using Materials.Infrastructure.Markup;

namespace Materials.IntegrationTests.Markup;

public class BodyTextTests
{
    [Theory]
    [InlineData("Dlaczego sen jest ważny")]
    [InlineData("melatonina")]
    [InlineData("Jeden cykl trwa około 90 minut")]
    [InlineData("Kiedy to za mało")]
    [InlineData("Pobierz dziennik snu")]
    [InlineData("17–19 °C")]
    public void Sample_body_text_contains_the_readable_text(string expected)
    {
        TestMarkup.Process(ValidationTests.ReadSample()).BodyText.Should().Contain(expected);
    }

    [Theory]
    [InlineData(":::")]
    [InlineData("{#")]
    [InlineData("s1")]
    [InlineData("fazy-snu")]
    [InlineData("sen-quiz-1")]
    [InlineData("https://")]
    [InlineData("warning")]
    [InlineData("**")]
    [InlineData("](")]
    [InlineData("example.org/")]
    [InlineData(SampleIds.RytmDobowy)]
    [InlineData(SampleIds.Drzemki)]
    [InlineData("Fazy snu w ciągu nocy")]
    [InlineData("pull")]
    public void Sample_body_text_has_no_syntax_ids_codes_addresses_or_variants(string unexpected)
    {
        TestMarkup.Process(ValidationTests.ReadSample()).BodyText.Should().NotContain(unexpected);
    }

    [Fact]
    public void Blocks_are_separated_by_a_single_line_break_and_empty_blocks_are_skipped()
    {
        const string markdown = $"## A {{#a}}\n\nTekst.\n\n:::content{{#m code={SampleIds.ContentA}}}\n:::\n\n---\n\nKoniec.";

        TestMarkup.Process(markdown).BodyText.Should().Be("A\nTekst.\nKoniec.");
    }

    [Fact]
    public void Multi_line_checklist_item_keeps_plain_braces_and_no_id_group()
    {
        var result = TestMarkup.Process(":::checklist{#l}\n- [ ] a {x}\n  b {#i1}\n:::");

        result.Errors.Should().BeEmpty();
        result.BodyText.Should().Be("• a {x} b");
    }

    [Fact]
    public void Nested_list_content_is_not_lost_or_reordered()
    {
        TestMarkup.Process("- a\n\n  tekst\n\n  - b\n  - c\n- d")
            .BodyText.Should().Be("• a\n\ntekst\n  • b\n  • c\n• d");
    }

    [Fact]
    public void Inline_links_contribute_their_text_only()
    {
        TestMarkup.Process($"Zobacz [poradnik](content:{SampleIds.ContentA}), [źródło](cite:z1) i [stronę](https://example.org/a).")
            .BodyText.Should().Be("Zobacz poradnik, źródło i stronę.");
    }

    [Fact]
    public void Link_block_contributes_title_and_source_without_the_address()
    {
        TestMarkup.Process(":::link{#n url=https://example.org/a title=Strona source=\"Serwis zdrowia\"}\n:::")
            .BodyText.Should().Be("Strona\nSerwis zdrowia");
    }

    [Fact]
    public void Images_contribute_their_captions_only()
    {
        const string markdown = $"![Alt jeden](media:{SampleIds.Id1} \"Podpis\")\n\n![Alt dwa](media:{SampleIds.Id2})\n\n:::gallery{{#g}}\n![Alt 3](media:{SampleIds.Id3} \"Podpis 3\")\n![Alt 4](media:{SampleIds.Id4})\n:::";

        TestMarkup.Process(markdown).BodyText.Should().Be("Podpis\nPodpis 3");
    }

    [Fact]
    public void Special_block_titles_labels_and_content_are_included_without_field_names_or_variants()
    {
        const string markdown = $":::callout{{#c variant=doctor title=\"Do lekarza\"}}\nGdy boli.\n:::\n\n:::video{{#v media={SampleIds.Id1} title=Film}}\n:::\n\n:::stat{{#s value=\"7 h\" label=snu}}\n:::";

        TestMarkup.Process(markdown).BodyText.Should().Be("Do lekarza\nGdy boli.\nFilm\n7 h — snu");
    }

    [Fact]
    public void Sample_body_text_contains_none_of_the_external_ids()
    {
        var bodyText = TestMarkup.Process(ValidationTests.ReadSample()).BodyText;

        bodyText.Should().NotBeEmpty();
        bodyText.Should().NotContainAny(
            SampleIds.FazySnu, SampleIds.Oddech478, SampleIds.RelaksacjaWieczorna,
            SampleIds.Sypialnia1, SampleIds.Sypialnia2, SampleIds.DziennikSnuPdf, SampleIds.SenQuiz1);
    }
}
