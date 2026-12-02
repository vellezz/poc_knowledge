using Materials.Domain.Markup;
using Materials.Domain.Tests.Markup;
using Materials.Infrastructure.Markup;

namespace Materials.IntegrationTests.Markup;

public class IdAssignmentTests
{
    private const string WithoutIds = """
        ## Wstęp

        Tekst bez id.

        :::callout{variant=info}
        Uwaga.
        :::

        :::faq
        ### Pytanie?
        Odpowiedź.
        :::

        :::checklist
        - [ ] Pierwsza
        - [ ] Druga
        :::

        ### Podrozdział
        """;

    private const string WithIds = """
        ## Wstęp {#h1}

        Tekst bez id.

        :::callout{#b1 variant=info}
        Uwaga.
        :::

        :::faq{#b2}
        ### Pytanie? {#h2}
        Odpowiedź.
        :::

        :::checklist{#b3}
        - [ ] Pierwsza {#i1}
        - [ ] Druga {#i2}
        :::

        ### Podrozdział {#h3}
        """;

    private static string Lf(string text) => text.ReplaceLineEndings("\n");

    private static string Crlf(string text) => text.ReplaceLineEndings("\r\n");

    [Fact]
    public void Sample_with_all_ids_is_returned_unchanged()
    {
        var sample = ValidationTests.ReadSample();

        var result = MarkupProcessor.Process(sample);

        result.IsValid.Should().BeTrue();
        result.Markdown.Should().Be(sample);
    }

    [Fact]
    public void Sample_with_crlf_is_returned_unchanged()
    {
        var sample = Crlf(ValidationTests.ReadSample());

        MarkupProcessor.Process(sample).Markdown.Should().Be(sample);
    }

    [Fact]
    public void Missing_ids_are_added_to_headings_special_blocks_faq_questions_and_checklist_items()
    {
        var result = MarkupProcessor.Process(Lf(WithoutIds));

        result.IsValid.Should().BeTrue();
        result.Markdown.Should().Be(Lf(WithIds));
    }

    [Fact]
    public void Assigning_ids_is_idempotent_and_gives_the_same_body_json()
    {
        var first = MarkupProcessor.Process(Lf(WithoutIds));

        var second = MarkupProcessor.Process(first.Markdown);

        second.IsValid.Should().BeTrue();
        second.Markdown.Should().Be(first.Markdown);
        second.BodyJson.Should().Be(first.BodyJson);
        second.BodyText.Should().Be(first.BodyText);
        second.ChecklistItems.Should().Equal(first.ChecklistItems);
    }

    [Fact]
    public void Body_json_uses_the_assigned_ids()
    {
        var result = MarkupProcessor.Process(Lf(WithoutIds));

        result.BodyJson.Should().Contain("\"id\":\"h1\"").And.Contain("\"id\":\"b2\"").And.Contain("\"id\":\"i2\"");
        result.ChecklistItems.Should().Equal(new ChecklistItemRef("b3", "i1"), new ChecklistItemRef("b3", "i2"));
    }

    [Fact]
    public void New_id_takes_the_smallest_unused_number()
    {
        const string markdown = ":::callout{#b1 variant=info}\nA\n:::\n\n:::callout{variant=tip}\nB\n:::";

        var result = MarkupProcessor.Process(markdown);

        result.Markdown.Should().Be(":::callout{#b1 variant=info}\nA\n:::\n\n:::callout{#b2 variant=tip}\nB\n:::");
    }

    [Fact]
    public void Numbers_are_counted_per_prefix_and_skip_ids_used_anywhere_in_the_document()
    {
        // h1 i h2 są zajęte (h2 przez blok specjalny), I1 też — porównanie bez rozróżniania wielkości liter.
        const string markdown = "## A\n\n## B {#h1}\n\n:::checklist{#h2}\n- [ ] X\n:::\n\n## C {#I1}\n\n:::faq\n### P\nO\n:::";

        var result = MarkupProcessor.Process(markdown);

        result.IsValid.Should().BeTrue();
        result.Markdown.Should().Be(
            "## A {#h3}\n\n## B {#h1}\n\n:::checklist{#h2}\n- [ ] X {#i2}\n:::\n\n## C {#I1}\n\n:::faq{#b1}\n### P {#h4}\nO\n:::");
    }

    [Theory]
    [InlineData(":::callout{variant=info}\nA\n:::", ":::callout{#b1 variant=info}\nA\n:::")]
    [InlineData(":::callout {variant=info}\nA\n:::", ":::callout {#b1 variant=info}\nA\n:::")]
    [InlineData(":::faq\n### P {#p}\nO\n:::", ":::faq{#b1}\n### P {#p}\nO\n:::")]
    [InlineData(":::faq{}\n### P {#p}\nO\n:::", ":::faq{#b1}\n### P {#p}\nO\n:::")]
    [InlineData(":::stat{value=1 label=x}\n:::", ":::stat{#b1 value=1 label=x}\n:::")]
    [InlineData("## Zbiory {a, b}", "## Zbiory {a, b} {#h1}")]
    [InlineData("## A ##", "## A ## {#h1}")]
    [InlineData("## A   ", "## A {#h1}   ")]
    [InlineData("Tytuł\n---\n\nTekst", "Tytuł {#h1}\n---\n\nTekst")]
    [InlineData(":::checklist{#l}\n- [ ] Długa\n  pozycja\n:::", ":::checklist{#l}\n- [ ] Długa\n  pozycja {#i1}\n:::")]
    [InlineData(":::checklist{#l}\n- [ ] a {x}\n  b\n:::", ":::checklist{#l}\n- [ ] a {x}\n  b {#i1}\n:::")]
    [InlineData(":::expandable{#x title=T}\n## W środku\n\nTekst\n:::",":::expandable{#x title=T}\n## W środku {#h1}\n\nTekst\n:::")]
    // Ostatnia linia, która jest samym znacznikiem listy, po dopisaniu tekstu zaczęłaby listę — znacznik jest escapowany.
    [InlineData("Tekst\n*\n---", "Tekst\n\\* {#h1}\n---")]
    [InlineData("Tekst\n 1.\n---", "Tekst\n 1\\. {#h1}\n---")]
    [InlineData(":::checklist{#l}\n- [ ] A\n  +\n:::", ":::checklist{#l}\n- [ ] A\n  \\+ {#i1}\n:::")]
    public void Id_is_written_into_the_source_without_touching_the_rest(string markdown, string expected)
    {
        var result = MarkupProcessor.Process(markdown);

        result.IsValid.Should().BeTrue();
        result.Markdown.Should().Be(expected);

        var again = MarkupProcessor.Process(result.Markdown);
        again.IsValid.Should().BeTrue();
        again.Markdown.Should().Be(result.Markdown);
        again.BodyJson.Should().Be(result.BodyJson);
    }

    [Fact]
    public void Heading_text_does_not_change_when_the_id_is_added()
    {
        var before = MarkupProcessor.Process("## Zbiory {a, b} ##\n\nTytuł\n---");

        before.BodyJson.Should().Contain("\"text\":\"Zbiory {a, b}\"").And.Contain("\"text\":\"Tytuł\"");
        MarkupProcessor.Process(before.Markdown).BodyJson.Should().Be(before.BodyJson);
    }

    [Fact]
    public void Crlf_input_keeps_crlf_and_changes_only_the_lines_that_got_an_id()
    {
        var input = Crlf(WithoutIds);

        var output = MarkupProcessor.Process(input).Markdown;

        output.Should().Be(Crlf(WithIds));
        output.Split("\r\n").Length.Should().Be(input.Split("\r\n").Length);
        output.Count(c => c == '\n').Should().Be(output.Split("\r\n").Length - 1, "każdy koniec linii zostaje CRLF");

        var inputLines = input.Split("\r\n");
        var outputLines = output.Split("\r\n");
        var changed = Enumerable.Range(0, inputLines.Length).Where(i => inputLines[i] != outputLines[i]).ToList();
        changed.Should().Equal(0, 4, 8, 9, 13, 14, 15, 18);
    }
}
