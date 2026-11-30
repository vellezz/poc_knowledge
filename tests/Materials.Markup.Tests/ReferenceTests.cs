using AwesomeAssertions;
using Xunit;

namespace Materials.Markup.Tests;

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
            new MarkupReference("quiz", "sen-quiz-1"));
        result.MediaCodes.Should().Equal(
            "dziennik-snu-pdf", "fazy-snu", "oddech-478", "relaksacja-wieczorna", "sypialnia-1", "sypialnia-2");
        result.ChecklistItems.Should().Equal(new ChecklistItemRef("l1", "i1"), new ChecklistItemRef("l1", "i2"));
    }

    [Fact]
    public void References_keep_the_order_of_first_occurrence_without_duplicates()
    {
        const string markdown = """
            Tekst [a](term:sen), [b](content:x), [c](term:sen), [d](content:sen).

            :::callout{#c variant=info}
            W ramce [e](cite:z2) i znów [f](content:x).
            :::

            :::embed{#e1 kind=exercise code=c1}
            :::

            :::embed{#e2 kind=tool code=c2}
            :::

            :::embed{#e3 kind=test code=c3}
            :::

            :::embed{#e4 kind=quiz code=c1}
            :::

            :::content{#m code=x}
            :::
            """;

        MarkupProcessor.Process(markdown).References.Should().Equal(
            new MarkupReference("term", "sen"),
            new MarkupReference("content", "x"),
            new MarkupReference("content", "sen"),
            new MarkupReference("cite", "z2"),
            new MarkupReference("exercise", "c1"),
            new MarkupReference("tool", "c2"),
            new MarkupReference("test", "c3"),
            new MarkupReference("quiz", "c1"));
    }

    [Fact]
    public void Media_codes_come_from_every_image_and_media_field_sorted_without_duplicates()
    {
        const string markdown = """
            ![Obraz](media:zeta)

            :::steps{#k}
            1. Krok
               ![Krok](media:krok-1)
            :::

            :::gallery{#g}
            ![A](media:alfa)
            ![Z](media:zeta)
            :::

            :::video{#v media=film}
            :::

            :::audio{#a media=dzwiek}
            :::

            :::attachment{#z media=alfa label=Plik}
            :::
            """;

        MarkupProcessor.Process(markdown).MediaCodes.Should().Equal("alfa", "dzwiek", "film", "krok-1", "zeta");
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
