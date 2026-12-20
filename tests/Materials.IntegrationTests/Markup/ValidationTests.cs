using Materials.Domain.Markup;
using Materials.Domain.Tests.Markup;
using Materials.Infrastructure.Markup;
using static Materials.Infrastructure.Markup.MarkupErrorCodes;

namespace Materials.IntegrationTests.Markup;

public class ValidationTests
{
    internal static string ReadSample() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "sample.md"));

    [Fact]
    public void Sample_from_spec_is_valid()
    {
        var result = TestMarkup.Process(ReadSample());

        result.Errors.Should().BeEmpty();
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \n\n\t\n")]
    [InlineData(null)]
    public void Empty_input_is_valid(string? markdown)
    {
        var result = TestMarkup.Process(markdown!);

        result.IsValid.Should().BeTrue();
        result.Errors.Should().BeEmpty();
    }

    [Fact]
    public void Missing_ids_are_not_an_error()
    {
        const string markdown = """
            ## Nagłówek

            :::callout{variant=info}
            Tekst
            :::

            :::checklist
            - [ ] Pozycja
            :::
            """;

        TestMarkup.Process(markdown).Errors.Should().BeEmpty();
    }

    public static TheoryData<string, string, int> SingleErrorCases() => new()
    {
        { "# Tytuł", H1NotAllowed, 1 },
        { "## A {#a}\n\n#### B {#b}", HeadingLevelSkipped, 3 },
        { "### A", HeadingLevelSkipped, 1 },
        { "Tekst <b>x</b> dalej.", HtmlNotAllowed, 1 },
        { "<div>\ntekst\n</div>", HtmlNotAllowed, 1 },
        { "```\nkod\n```", CodeNotAllowed, 1 },
        { "    kod wcięty", CodeNotAllowed, 1 },
        { "Tekst `x` dalej.", CodeNotAllowed, 1 },
        { "| a | b | c | d |\n| --- | --- | --- | --- |\n| 1 | 2 | 3 | 4 |", TableTooWide, 1 },
        { "- a\n    - b\n        - c", ListTooDeep, 3 },
        { "![a](https://x/y.png)", ImageUrlNotAllowed, 1 },
        { $"![](media:{SampleIds.Id1})", ImageAltMissing, 1 },
        { "[x](http://a)", LinkSchemeNotAllowed, 1 },
        { "[x](mailto:a@b)", LinkSchemeNotAllowed, 1 },
        { "[x](javascript:1)", LinkSchemeNotAllowed, 1 },
        { "[x](#nie-ma)", LinkPlaceMissing, 1 },
        { "## A {#a}\n\nTekst [x](#b) dalej.", LinkPlaceMissing, 3 },
        { "## A {#a}\n\n[x](#ą)", InvalidCode, 3 },
        { "~~x~~", InlineNotAllowed, 1 },
        { $"Tekst ![a](media:{SampleIds.Id1}) dalej.", InlineNotAllowed, 1 },
        { ":::foo{#a}\n:::", UnknownBlock, 1 },
        { ":::callout{#a variant=info color=red}\nTekst\n:::", UnknownField, 1 },
        { ":::callout{#a}\nTekst\n:::", MissingField, 1 },
        { ":::callout{#a variant=big}\nTekst\n:::", InvalidFieldValue, 1 },
        { $":::embed{{#e kind=game code={SampleIds.Id1}}}\n:::", InvalidFieldValue, 1 },
        { $":::video{{#v media={SampleIds.Id1}}}\nAkapit\n:::", InvalidBlockContent, 2 },
        { ":::takeaways{#t}\n1. a\n2. b\n:::", InvalidBlockContent, 2 },
        { ":::steps{#k}\n- a\n- b\n:::", InvalidBlockContent, 2 },
        { $":::gallery{{#g}}\n![a](media:{SampleIds.Id1})\n:::", GallerySize, 1 },
        { Gallery(11), GallerySize, 1 },
        { ":::expandable{#x title=T}\n:::callout{#c variant=info}\nTekst\n:::\n:::", NestedBlock, 2 },
        { ":::callout{#a variant=info}\nTekst", UnclosedBlock, 1 },
        { ":::callout{#a variant=info}\nA\n:::\n\n:::callout{#a variant=tip}\nB\n:::", DuplicateId, 5 },
        { "## A {#a_b}", InvalidId, 1 },
        { "## A {#ą}", InvalidId, 1 },
        { "Tekst [x](content:Zły Kod) dalej.", InvalidCode, 1 },
        { ":::video{#v media=\"a b\"}\n:::", InvalidCode, 1 },
        { new string('a', MarkdigMarkupProcessor.MaxBodyLength + 1), BodyTooLarge, 1 },
    };

    [Theory]
    [MemberData(nameof(SingleErrorCases))]
    public void Invalid_construct_gives_exactly_one_error(string markdown, string code, int line)
    {
        var result = TestMarkup.Process(markdown);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle()
            .Which.Should().Match<MarkupError>(e => e.Code == code && e.Line == line && e.Message.Length > 0);
    }

    public static TheoryData<string, string, int> MoreSingleErrorCases() => new()
    {
        { ":::callout{#a variant=info}\n- a\n    - b\n        - c\n:::", ListTooDeep, 4 },
        { ":::checklist{#l}\n- [ ] A {#i1}\n- [ ] B {#i1}\n:::", DuplicateId, 3 },
        { ":::checklist{#l}\n- [x] A {#i1}\n:::", InvalidBlockContent, 2 },
        { "- [ ] zadanie poza blokiem", InlineNotAllowed, 1 },
        { $":::callout{{#c variant=info}}\n![Obraz](media:{SampleIds.Id1})\n:::", InvalidBlockContent, 2 },
        { ":::faq{#f}\n### Pytanie bez odpowiedzi\n:::", InvalidBlockContent, 2 },
        { ":::link{#n url=http://a title=T}\n:::", InvalidFieldValue, 1 },
        { ":::callout{#a variant=info .klasa}\nx\n:::", UnknownField, 1 },
        { "## A {#a x=1}", UnknownField, 1 },
        { "Tekst\n:::", UnknownBlock, 2 },
        { "## A [x](content:abc)", InlineNotAllowed, 1 },
        { "###### Za głęboko", HeadingLevelSkipped, 1 },
    };

    [Theory]
    [InlineData("Tekst [x][r].\n\n[r]: https://a.org")]
    [InlineData($"Obraz ![x][r]\n\n[r]: media:{SampleIds.Id1}")]
    [InlineData("Tekst[^1].\n\n[^1]: Przypis.")]
    public void Reference_style_links_images_and_footnotes_are_rejected(string markdown)
    {
        var result = TestMarkup.Process(markdown);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Code == UnknownBlock);
    }

    [Theory]
    [MemberData(nameof(MoreSingleErrorCases))]
    public void Other_rules_give_exactly_one_error(string markdown, string code, int line) =>
        Invalid_construct_gives_exactly_one_error(markdown, code, line);

    [Theory]
    [InlineData("Tekst \\[a\\](b) i \\[c](d) dalej.")]
    [InlineData("Zbiór [a, b] (opcjonalnie) i f(x).")]
    [InlineData($"Tekst [x](content:{SampleIds.ContentA}), [y](https://example.org/a?b=c), [1](cite:z1) i [t](term:sen).")]
    [InlineData($":::steps{{#k}}\n1. Krok\n   ![Obraz](media:{SampleIds.Id1})\n2. Krok drugi\n:::")]
    [InlineData("## A {#a}\n\n:::expandable{#x title=T}\n### B {#b}\n\nTekst\n:::")]
    [InlineData("[niżej](#cel) i [tu](#A)\n\n## A {#a}\n\n:::callout{#cel variant=info}\nTekst\n:::")]
    [InlineData("Twarde  \nłamanie linii i **pogrubienie *z kursywą***.")]
    [InlineData("Przedział [0, 1) jest otwarty.")]
    [InlineData("Tekst [a][b] dalej.")]
    [InlineData("Tekst [ otwarty")]
    [InlineData("Tekst [sic] i [1] dalej.")]
    [InlineData("- Pozycja z przedziałem [0, 1)\n- [ otwarty nawias")]
    [InlineData("| Przedział | Opis |\n| --- | --- |\n| [0, 1) | otwarty z prawej |")]
    [InlineData(":::callout{#c variant=info}\nPrzedział [0, 1) i [a][b].\n:::")]
    public void Allowed_constructs_are_valid(string markdown)
    {
        TestMarkup.Process(markdown).Errors.Should().BeEmpty();
    }

    public static TheoryData<string, string, int> TrailingIdGroupCases() => new()
    {
        { "## A{#a}", InvalidId, 1 },
        { "## A {#a} {#b}", InvalidId, 1 },
        { ":::checklist{#l}\n- [ ] A{#i1}\n:::", InvalidId, 2 },
        { ":::checklist{#l}\n- [ ] A {#i1} {#i2}\n:::", InvalidId, 2 },
        { "## A {#a} ## {#b}", InvalidId, 1 },
    };

    public static TheoryData<string, int> ListItemShapeCases() => new()
    {
        { "- a\n  1. b\n  - c", 3 },
        { "- a\n  - b\n  1. c", 3 },
        { "- a\n\n  - b\n\n  tail", 5 },
        { ":::callout{#c variant=info}\n- a\n  - b\n  1. c\n:::", 4 },
        { ":::expandable{#x title=T}\n- a\n\n  - b\n\n  tail\n:::", 6 },
        { ":::faq{#f}\n### P {#p}\n- a\n  - b\n  1. c\n:::", 5 },
        { ":::takeaways{#t}\n- a\n\n  - b\n\n  tail\n:::", 6 },
        { ":::steps{#k}\n1. a\n   - b\n   1. c\n:::", 4 },
    };

    [Theory]
    [MemberData(nameof(ListItemShapeCases))]
    public void List_item_has_text_then_at_most_one_nested_list(string markdown, int line) =>
        Invalid_construct_gives_exactly_one_error(markdown, InvalidBlockContent, line);

    [Theory]
    [InlineData("- a\n\n  b\n\n  - c\n  - d\n- e")]
    [InlineData(":::callout{#c variant=info}\n- a\n\n  b\n  1. c\n:::")]
    [InlineData(":::steps{#k}\n1. a\n\n   b\n   - c\n:::")]
    public void List_item_with_paragraphs_then_one_nested_list_is_valid(string markdown)
    {
        var result = TestMarkup.Process(markdown);

        result.Errors.Should().BeEmpty();
        result.BodyText.Should().Contain("c");
    }

    public static TheoryData<string, int> StrayIdGroupCases() => new()
    {
        { ":::checklist{#l}\n- [ ] a {#x}\n  b\n:::", 2 },
        { ":::checklist{#l}\n- [ ] a{#x}\n  b {#i1}\n:::", 2 },
        { "Tytuł {#x}\ndalej\n---", 1 },
        { "## Wstęp {#w}\n\nA\nB {#x}\nC\n---", 4 },
        { "Tekst.\r\n\r\nA {#x}\r\nB\r\n---", 3 },
    };

    [Theory]
    [MemberData(nameof(StrayIdGroupCases))]
    public void Id_group_ending_a_line_that_is_not_the_last_line_is_an_invalid_id(string markdown, int line) =>
        Invalid_construct_gives_exactly_one_error(markdown, InvalidId, line);

    [Theory]
    [InlineData($":::steps{{#k}}\n1. Krok\n   ![A](media:{SampleIds.Id1})\n   ![B](media:{SampleIds.Id2})\n:::", 4)]
    [InlineData($":::steps{{#k}}\n1. Krok\n2. Krok ![A](media:{SampleIds.Id1}) i **![B](media:{SampleIds.Id2})**\n:::", 3)]
    public void Step_with_more_than_one_image_is_invalid(string markdown, int line) =>
        Invalid_construct_gives_exactly_one_error(markdown, InvalidBlockContent, line);

    [Fact]
    public void Heading_id_before_the_closing_hashes_is_the_heading_id()
    {
        var result = TestMarkup.Process("## A {#a} ##");

        result.Errors.Should().BeEmpty();
        result.Markdown.Should().Be("## A {#a} ##");
        result.BodyJson.Should().Contain("\"id\":\"a\",\"level\":2,\"text\":\"A\"");
    }

    [Theory]
    [MemberData(nameof(TrailingIdGroupCases))]
    public void Id_group_glued_to_text_or_given_twice_is_an_invalid_id(string markdown, string code, int line) =>
        Invalid_construct_gives_exactly_one_error(markdown, code, line);

    [Theory]
    [InlineData("## Zbiory {a, b} {#z}", "Zbiory {a, b}")]
    [InlineData("## Zbiory {a, b}", "Zbiory {a, b}")]
    [InlineData(":::checklist{#l}\n- [ ] Zbiory {a, b} {#i1}\n:::", "Zbiory {a, b}")]
    public void Braces_that_are_not_an_id_group_are_plain_text(string markdown, string text)
    {
        var result = TestMarkup.Process(markdown);

        result.Errors.Should().BeEmpty();
        result.BodyText.Should().Contain(text);
    }

    [Fact]
    public void Gallery_with_two_to_ten_images_is_valid()
    {
        TestMarkup.Process(Gallery(2)).Errors.Should().BeEmpty();
        TestMarkup.Process(Gallery(10)).Errors.Should().BeEmpty();
    }

    [Fact]
    public void Faq_questions_are_exempt_from_heading_level_rule_and_do_not_change_previous_level()
    {
        const string markdown = """
            :::faq{#f}
            ### Pytanie pierwsze {#p1}
            Odpowiedź.
            :::

            ## Rozdział {#a}

            :::faq{#f2}
            ### Pytanie drugie {#p2}
            Odpowiedź.
            :::

            #### Za głęboko {#c}
            """;

        var errors = TestMarkup.Process(markdown).Errors;

        errors.Should().ContainSingle()
            .Which.Should().Match<MarkupError>(e => e.Code == HeadingLevelSkipped && e.Line == 13);
    }

    private const string MultipleErrors = """
        # Tytuł

        Tekst `kod`.

        :::callout{#c1 variant=info}
        Tekst
        :::

        ![a](https://x/y.png)

        :::callout{#c1 variant=tip}
        Tekst <b>x</b>
        :::
        """;

    [Fact]
    public void Multiple_errors_are_returned_together_sorted_by_line()
    {
        var errors = TestMarkup.Process(MultipleErrors).Errors;

        errors.Select(e => (e.Code, e.Line)).Should().Equal(
            (H1NotAllowed, 1),
            (CodeNotAllowed, 3),
            (ImageUrlNotAllowed, 9),
            (DuplicateId, 11),
            (HtmlNotAllowed, 12));
    }

    [Fact]
    public void Crlf_line_endings_give_the_same_errors_and_lines()
    {
        var lf = TestMarkup.Process(MultipleErrors.ReplaceLineEndings("\n")).Errors;
        var crlf = TestMarkup.Process(MultipleErrors.ReplaceLineEndings("\r\n")).Errors;

        crlf.Should().Equal(lf);
        lf.Should().HaveCount(5);
    }

    [Fact]
    public void Sample_with_crlf_line_endings_is_valid()
    {
        TestMarkup.Process(ReadSample().ReplaceLineEndings("\r\n")).Errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData(">")]
    [InlineData("[")]
    [InlineData("*")]
    [InlineData("- ")]
    [InlineData(":::callout{#a variant=info}\n")]
    [InlineData("{")]
    public void Pathological_input_does_not_throw(string fragment)
    {
        var markdown = string.Concat(Enumerable.Repeat(fragment, 20_000));

        var act = () => TestMarkup.Process(markdown);

        act.Should().NotThrow();
    }

    public static TheoryData<string, int> TextCodesAsExternalIdCases() => new()
    {
        { "![a](media:fazy-snu)", 1 },
        { ":::video{#v media=oddech-478}\n:::", 1 },
        { ":::audio{#a media=nagranie}\n:::", 1 },
        { ":::attachment{#z media=x label=y}\n:::", 1 },
        { ":::embed{#e kind=quiz code=sen-quiz-1}\n:::", 1 },
        { ":::embed{#e kind=tool code=sen-narzedzie}\n:::", 1 },
        { $":::gallery{{#g}}\n![a](media:{SampleIds.Id1})\n![b](media:fazy-snu)\n:::", 3 },
        { $":::steps{{#k}}\n1. Krok\n   ![Obraz](media:krok-1)\n:::", 3 },
        { $"## A\n\n![a](media:{SampleIds.Id1}00)", 3 },
        { $"![a](media:{SampleIds.Id1[1..]})", 1 },
        { "![a](media:7n42DGM5Tflk9n8mt7Fhc8)", 1 },
        { ":::embed{#e kind=quiz code=00000000-0000-0000-0000-000000000001}\n:::", 1 },
    };

    [Theory]
    [MemberData(nameof(TextCodesAsExternalIdCases))]
    public void Text_code_in_an_external_id_position_gives_exactly_one_invalid_code(string markdown, int line)
    {
        var result = TestMarkup.Process(markdown);

        result.Errors.Should().ContainSingle()
            .Which.Should().Match<MarkupError>(e => e.Code == InvalidCode && e.Line == line && e.Message.Length > 0);
    }

    [Theory]
    [InlineData($"![a](media:{SampleIds.FazySnu})")]
    [InlineData($":::video{{#v media={SampleIds.Oddech478}}}\n:::")]
    [InlineData($":::audio{{#a media={SampleIds.RelaksacjaWieczorna}}}\n:::")]
    [InlineData($":::attachment{{#z media={SampleIds.DziennikSnuPdf} label=y}}\n:::")]
    [InlineData($":::embed{{#e kind=quiz code={SampleIds.SenQuiz1}}}\n:::")]
    [InlineData($":::embed{{#e kind=exercise code={SampleIds.UpperA}}}\n:::")]
    [InlineData($":::gallery{{#g}}\n![a](media:{SampleIds.Sypialnia1})\n![b](media:{SampleIds.Sypialnia2})\n:::")]
    [InlineData($":::steps{{#k}}\n1. Krok\n   ![Obraz](media:{SampleIds.LowerA})\n:::")]
    public void Base62_ids_are_valid_in_external_id_positions(string markdown)
    {
        TestMarkup.Process(markdown).Errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData($"[x](content:{SampleIds.RytmDobowy})")]
    [InlineData($":::content{{#m code={SampleIds.Drzemki}}}\n:::")]
    [InlineData("[x](term:melatonina)")]
    [InlineData("[1](cite:z1)")]
    public void A_content_is_named_by_its_id_and_own_text_codes_keep_their_rule(string markdown)
    {
        TestMarkup.Process(markdown).Errors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("[x](content:rytm-dobowy)", 1)]
    [InlineData($"[x](content:{SampleIds.FazySnu})", 1)]
    [InlineData(":::content{#m code=drzemki}\n:::", 1)]
    [InlineData($":::content{{#m code={SampleIds.FazySnu}}}\n:::", 1)]
    [InlineData(":::content{#m code=0192f4a16b3c7d2e8f415a6b7c8d9e01}\n:::", 1)]
    public void A_content_position_without_an_id_gives_exactly_one_invalid_code(string markdown, int line)
    {
        var result = TestMarkup.Process(markdown);

        result.Errors.Should().ContainSingle()
            .Which.Should().Match<MarkupError>(e => e.Code == InvalidCode && e.Line == line && e.Message.Length > 0);
    }

    [Fact]
    public void Sample_in_the_spec_equals_the_sample_file()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "docs", "spec", "materials-domain.md")))
        {
            directory = directory.Parent;
        }

        directory.Should().NotBeNull("specyfikacja leży w docs/spec repozytorium");
        var lines = File.ReadAllText(Path.Combine(directory!.FullName, "docs", "spec", "materials-domain.md"))
            .ReplaceLineEndings("\n").Split('\n');
        var start = Array.IndexOf(lines, "````markdown");
        start.Should().BeGreaterThanOrEqualTo(0);
        var end = Array.IndexOf(lines, "````", start + 1);
        end.Should().BeGreaterThan(start);

        var fromSpec = string.Join("\n", lines[(start + 1)..end]);

        fromSpec.Should().Be(ReadSample().ReplaceLineEndings("\n").TrimEnd('\n'));
    }

    private static string Gallery(int images) =>
        ":::gallery{#g}\n"
        + string.Concat(Enumerable.Range(1, images).Select(i => $"![Obraz {i}](media:{SampleIds.Id1})\n"))
        + ":::";
}
