using Materials.Domain.Common;
using Materials.Domain.Markup;
using Materials.Domain.Tests.Markup;
using Materials.Infrastructure.Markup;

namespace Materials.IntegrationTests.Markup;

public class ReferenceTests
{
    private static IEnumerable<string> Keys(MarkupResult result)
        => result.References.Select(r => $"{EnumText.ToText(r.Kind)}:{r.Code ?? (r.Kind == ReferenceKind.Content ? r.ExternalId!.Value.ToString() : ExternalId.Format(r.ExternalId!.Value))}");

    private static IEnumerable<string> MediaCodes(MarkupResult result) => result.MediaIds.Select(ExternalId.Format);

    [Fact]
    public void Sample_references_media_and_checklist_items()
    {
        var result = TestMarkup.Process(ValidationTests.ReadSample());

        Keys(result).Should().Equal(
            "term:melatonina",
            $"content:{SampleIds.RytmDobowy}",
            $"content:{SampleIds.Drzemki}",
            $"quiz:{SampleIds.SenQuiz1}");
        result.Citations.Select(c => c.Code).Should().Equal("z1");
        MediaCodes(result).Should().Equal(
            SampleIds.Sypialnia2, SampleIds.FazySnu, SampleIds.RelaksacjaWieczorna, SampleIds.Oddech478, SampleIds.Sypialnia1, SampleIds.DziennikSnuPdf);
        result.ChecklistItems.Should().Equal(new ChecklistItemRef("l1", "i1"), new ChecklistItemRef("l1", "i2"));
    }

    [Fact]
    public void References_keep_the_order_of_first_occurrence_without_duplicates()
    {
        const string markdown = $$"""
            Tekst [a](term:sen), [b](content:{{SampleIds.ContentA}}), [c](term:sen), [d](content:{{SampleIds.ContentB}}).

            :::callout{#c variant=info}
            W ramce [e](cite:z2) i znów [f](content:{{SampleIds.ContentA}}).
            :::

            :::embed{#e1 kind=exercise code={{SampleIds.Id1}}}
            :::

            :::embed{#e2 kind=tool code={{SampleIds.Id2}}}
            :::

            :::embed{#e3 kind=test code={{SampleIds.Id3}}}
            :::

            :::embed{#e4 kind=quiz code={{SampleIds.Id1}}}
            :::

            :::content{#m code={{SampleIds.ContentA}}}
            :::
            """;

        var result = TestMarkup.Process(markdown);

        Keys(result).Should().Equal(
            "term:sen",
            $"content:{SampleIds.ContentA}",
            $"content:{SampleIds.ContentB}",
            $"exercise:{SampleIds.Id1}",
            $"tool:{SampleIds.Id2}",
            $"test:{SampleIds.Id3}",
            $"quiz:{SampleIds.Id1}");
        result.Citations.Should().Equal(new MarkupCitation("z2", 4));
    }

    [Fact]
    public void Each_reference_carries_the_line_of_its_first_occurrence()
    {
        const string markdown = $$"""
            Wstęp.

            Akapit w dwóch liniach,
            z [pojęciem](term:sen) i [źródłem](cite:z1).

            - punkt [materiał](content:{{SampleIds.ContentA}})

            :::content{#m code={{SampleIds.ContentB}}}
            :::

            :::embed{#e kind=quiz code={{SampleIds.Id1}}}
            :::

            Znów [pojęcie](term:sen).
            """;

        var result = TestMarkup.Process(markdown);

        result.Errors.Should().BeEmpty();
        result.References.Select(r => (r.Kind, r.Line)).Should().Equal(
            (ReferenceKind.Term, 4), (ReferenceKind.Content, 6), (ReferenceKind.Content, 8), (ReferenceKind.Quiz, 11));
        result.Citations.Should().Equal(new MarkupCitation("z1", 4));
    }

    [Fact]
    public void Media_codes_come_from_every_image_and_media_field_sorted_without_duplicates()
    {
        const string markdown = $$"""
            ![Obraz](media:{{SampleIds.FazySnu}})

            :::steps{#k}
            1. Krok
               ![Krok](media:{{SampleIds.Sypialnia1}})
            :::

            :::gallery{#g}
            ![A](media:{{SampleIds.Oddech478}})
            ![Z](media:{{SampleIds.FazySnu}})
            :::

            :::video{#v media={{SampleIds.RelaksacjaWieczorna}}}
            :::

            :::audio{#a media={{SampleIds.Sypialnia2}}}
            :::

            :::attachment{#z media={{SampleIds.Oddech478}} label=Plik}
            :::
            """;

        MediaCodes(TestMarkup.Process(markdown)).Should().Equal(
            SampleIds.Sypialnia2, SampleIds.FazySnu, SampleIds.RelaksacjaWieczorna, SampleIds.Oddech478, SampleIds.Sypialnia1);
    }

    [Fact]
    public void Media_codes_are_sorted_ordinally_and_differing_only_in_case_are_different_media()
    {
        var markdown = $"![a](media:{SampleIds.LowerA})\n\n![b](media:{SampleIds.UpperA})\n\n![c](media:{SampleIds.LowerA})";

        var result = TestMarkup.Process(markdown);

        result.IsValid.Should().BeTrue();
        MediaCodes(result).Should().Equal(SampleIds.UpperA, SampleIds.LowerA);
    }

    [Fact]
    public void Embeds_with_the_same_code_and_kind_are_one_reference()
    {
        var markdown = $":::embed{{#e1 kind=quiz code={SampleIds.SenQuiz1}}}\n:::\n\n:::embed{{#e2 kind=quiz code={SampleIds.SenQuiz1}}}\n:::";

        Keys(TestMarkup.Process(markdown)).Should().Equal($"quiz:{SampleIds.SenQuiz1}");
    }

    [Fact]
    public void External_codes_differing_only_in_case_are_different_references()
    {
        var markdown = $":::embed{{#e1 kind=quiz code={SampleIds.UpperA}}}\n:::\n\n:::embed{{#e2 kind=quiz code={SampleIds.LowerA}}}\n:::";

        var result = TestMarkup.Process(markdown);

        result.IsValid.Should().BeTrue();
        Keys(result).Should().Equal($"quiz:{SampleIds.UpperA}", $"quiz:{SampleIds.LowerA}");
    }

    [Fact]
    public void Own_codes_and_content_ids_are_compared_without_regard_to_case()
    {
        var result = TestMarkup.Process($"[a](content:{SampleIds.ContentA.ToUpperInvariant()}) [b](content:{SampleIds.ContentA}) [c](term:Sen) [d](term:sen) [e](cite:Z1) [f](cite:z1)");

        Keys(result).Should().Equal($"content:{SampleIds.ContentA}", "term:Sen");
        result.Citations.Select(c => c.Code).Should().Equal("Z1");
    }

    [Fact]
    public void Url_links_are_not_references()
    {
        TestMarkup.Process("[a](https://example.org)")
            .References.Should().BeEmpty();
        TestMarkup.Process(":::link{#n url=https://example.org title=T}\n:::")
            .References.Should().BeEmpty();
    }

    [Fact]
    public void Links_to_a_place_in_the_text_are_not_references()
    {
        var result = TestMarkup.Process("[a](#cel)\n\n## Cel {#cel}");

        result.Errors.Should().BeEmpty();
        result.References.Should().BeEmpty();
        result.Citations.Should().BeEmpty();
    }

    [Fact]
    public void Checklist_items_use_assigned_ids()
    {
        var result = TestMarkup.Process(":::checklist\n- [ ] A\n- [ ] B {#x}\n:::\n\n:::checklist{#l2}\n- [ ] C\n:::");

        result.ChecklistItems.Should().Equal(
            new ChecklistItemRef("b1", "i1"),
            new ChecklistItemRef("b1", "x"),
            new ChecklistItemRef("l2", "i2"));
    }
}
