using Materials.Domain.Markup;
using Materials.Domain.Tests.Markup;
using Materials.Infrastructure.Markup;

namespace Materials.IntegrationTests.Markup;

public class ReferenceTests
{
    [Fact]
    public void Sample_references_media_and_checklist_items()
    {
        var result = MarkupProcessor.Process(ValidationTests.ReadSample());

        result.References.Should().Equal(
            new MarkupReference("cite", "z1"),
            new MarkupReference("term", "melatonina"),
            new MarkupReference("content", "rytm-dobowy"),
            new MarkupReference("content", "drzemki"),
            new MarkupReference("quiz", SampleIds.SenQuiz1));
        result.MediaCodes.Should().Equal(
            SampleIds.Sypialnia2, SampleIds.FazySnu, SampleIds.RelaksacjaWieczorna, SampleIds.Oddech478, SampleIds.Sypialnia1, SampleIds.DziennikSnuPdf);
        result.ChecklistItems.Should().Equal(new ChecklistItemRef("l1", "i1"), new ChecklistItemRef("l1", "i2"));
    }

    [Fact]
    public void References_keep_the_order_of_first_occurrence_without_duplicates()
    {
        const string markdown = $$"""
            Tekst [a](term:sen), [b](content:x), [c](term:sen), [d](content:sen).

            :::callout{#c variant=info}
            W ramce [e](cite:z2) i znów [f](content:x).
            :::

            :::embed{#e1 kind=exercise code={{SampleIds.Id1}}}
            :::

            :::embed{#e2 kind=tool code={{SampleIds.Id2}}}
            :::

            :::embed{#e3 kind=test code={{SampleIds.Id3}}}
            :::

            :::embed{#e4 kind=quiz code={{SampleIds.Id1}}}
            :::

            :::content{#m code=x}
            :::
            """;

        MarkupProcessor.Process(markdown).References.Should().Equal(
            new MarkupReference("term", "sen"),
            new MarkupReference("content", "x"),
            new MarkupReference("content", "sen"),
            new MarkupReference("cite", "z2"),
            new MarkupReference("exercise", SampleIds.Id1),
            new MarkupReference("tool", SampleIds.Id2),
            new MarkupReference("test", SampleIds.Id3),
            new MarkupReference("quiz", SampleIds.Id1));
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

        MarkupProcessor.Process(markdown).MediaCodes.Should().Equal(
            SampleIds.Sypialnia2, SampleIds.FazySnu, SampleIds.RelaksacjaWieczorna, SampleIds.Oddech478, SampleIds.Sypialnia1);
    }

    [Fact]
    public void Media_codes_are_sorted_ordinally_and_differing_only_in_case_are_different_media()
    {
        var markdown = $"![a](media:{SampleIds.LowerA})\n\n![b](media:{SampleIds.UpperA})\n\n![c](media:{SampleIds.LowerA})";

        var result = MarkupProcessor.Process(markdown);

        result.IsValid.Should().BeTrue();
        result.MediaCodes.Should().Equal(SampleIds.UpperA, SampleIds.LowerA);
    }

    [Fact]
    public void Embeds_with_the_same_code_and_kind_are_one_reference()
    {
        var markdown = $":::embed{{#e1 kind=quiz code={SampleIds.SenQuiz1}}}\n:::\n\n:::embed{{#e2 kind=quiz code={SampleIds.SenQuiz1}}}\n:::";

        MarkupProcessor.Process(markdown).References.Should().Equal(new MarkupReference("quiz", SampleIds.SenQuiz1));
    }

    [Fact]
    public void External_codes_differing_only_in_case_are_different_references()
    {
        var markdown = $":::embed{{#e1 kind=quiz code={SampleIds.UpperA}}}\n:::\n\n:::embed{{#e2 kind=quiz code={SampleIds.LowerA}}}\n:::";

        var result = MarkupProcessor.Process(markdown);

        result.IsValid.Should().BeTrue();
        result.References.Should().Equal(new MarkupReference("quiz", SampleIds.UpperA), new MarkupReference("quiz", SampleIds.LowerA));
    }

    [Fact]
    public void Own_codes_are_still_compared_without_regard_to_case()
    {
        MarkupProcessor.Process("[a](content:Sen) [b](content:sen) [c](term:Sen) [d](cite:Z1) [e](cite:z1)")
            .References.Should().Equal(
                new MarkupReference("content", "Sen"),
                new MarkupReference("term", "Sen"),
                new MarkupReference("cite", "Z1"));
    }

    [Fact]
    public void Url_links_are_not_references()
    {
        MarkupProcessor.Process("[a](https://example.org)")
            .References.Should().BeEmpty();
        MarkupProcessor.Process(":::link{#n url=https://example.org title=T}\n:::")
            .References.Should().BeEmpty();
    }

    [Fact]
    public void Checklist_items_use_assigned_ids()
    {
        var result = MarkupProcessor.Process(":::checklist\n- [ ] A\n- [ ] B {#x}\n:::\n\n:::checklist{#l2}\n- [ ] C\n:::");

        result.ChecklistItems.Should().Equal(
            new ChecklistItemRef("b1", "i1"),
            new ChecklistItemRef("b1", "x"),
            new ChecklistItemRef("l2", "i2"));
    }
}
