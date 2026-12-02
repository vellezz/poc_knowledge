using Materials.Domain.Markup;
using Materials.Domain.Tests.Markup;
using Materials.Infrastructure.Markup;

namespace Materials.IntegrationTests.Markup;

/// <summary>
/// Dokumenty składane losowo (stałe ziarna) z fragmentów dialektu: przetwarzanie nigdy nie rzuca wyjątku,
/// walidator i budowa modelu się zgadzają (brak <c>internal_error</c>), nadawanie id jest idempotentne,
/// a składnia nie przecieka do <c>BodyText</c>.
/// </summary>
public class ProcessingPropertyTests
{
    private const int DocumentsPerSeed = 1000;

    private static readonly string[] Fragments =
    [
        "## A", "## B {#x}", "### C", "Tytuł\n---", "Linia\ndruga\n---", "## A ##", "## A{#q}", "## Z {a, b}", "##", "## {#e1}",
        "## A {#a} ##", "Zbiór {a} {b}", "# H1", "Tekst \\", "x\n===",
        "Tekst *k* **b** [l](term:t) [u](https://e.org/a) [", "Tekst [0, 1)", "a  \nb", "[x]", "*", "**", "<b>", "`c`",
        "- a\n- b\n    - c", "1. x\n2. y", "3. x\n4. y", "- a\n\n  b\n\n  - c", "- a\n  1. b\n  - c", "- a\n\n  - b\n\n  tail",
        "1.", "1)", "+", "-", "- [ ] poza",
        "> cytat", $"![Alt](media:{SampleIds.Id1} \"Podpis\")", "---", "| a | b |\n| --- | --- |\n| 1 | 2 |",
        ":::callout{variant=info}\nTekst\n:::", ":::callout {#c variant=tip title=\"T\"}\n- l\n:::", ":::faq\n### P\nO\n:::",
        ":::faq{}\n### P {#p}\nO\n\n### Q\n- o\n:::", ":::checklist\n- [ ] A\n- [ ] B {#i1}\n:::",
        ":::checklist{title=X}\n- [ ] Długa\n  linia\n:::", ":::checklist\n- [ ] A\n*\n:::", ":::checklist\n- [ ] A\n  1)\n:::",
        ":::checklist\n- [ ] a {#x}\n  b\n:::", ":::checklist\n- [ ] a {x}\n  b\n:::",
        $":::steps\n1. K\n   ![O](media:{SampleIds.Id2})\n:::", ":::steps\n2. K\n3. L\n:::", ":::takeaways\n- t\n:::", ":::expandable{title=E}\n## W\n\nT\n:::",
        $":::gallery\n![a](media:{SampleIds.Id1})\n![b](media:{SampleIds.Id3})\n:::", $":::video{{media={SampleIds.Id4}}}\n:::", $":::audio{{media={SampleIds.Id1} title=T}}\n:::",
        ":::stat{value=1 label=l}\n:::", $":::attachment{{media={SampleIds.Id2} label=L}}\n:::", ":::content{code=c}\n:::",
        ":::link{url=https://e.org title=T}\n:::", $":::embed{{kind=quiz code={SampleIds.Id3}}}\n:::", ":::quote{author=A}\nQ\n:::",
        "{", "}", ":::", "\t", "  ",
    ];

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Generated_documents_are_processed_consistently(int seed)
    {
        var random = new Random(seed);
        var valid = 0;

        for (var n = 0; n < DocumentsPerSeed; n++)
        {
            var markdown = Generate(random);

            var result = MarkupProcessor.Process(markdown);

            result.Errors.Should().NotContain(e => e.Code == "internal_error", Describe(markdown));
            if (!result.IsValid)
            {
                continue;
            }

            valid++;
            var again = MarkupProcessor.Process(result.Markdown);
            again.IsValid.Should().BeTrue(Describe(markdown));
            again.Markdown.Should().Be(result.Markdown, Describe(markdown));
            again.BodyJson.Should().Be(result.BodyJson, Describe(markdown));
            result.BodyText.Should().NotContainAny([":::", "{#", "]("], Describe(markdown));
        }

        valid.Should().BeGreaterThan(DocumentsPerSeed / 10, "generator ma dawać także poprawne dokumenty");
    }

    private static string Generate(Random random)
    {
        var separator = random.Next(3) switch
        {
            0 => "\n\n",
            1 => "\r\n\r\n",
            _ => "\n",
        };
        var markdown = string.Join(separator, Enumerable.Range(0, random.Next(1, 8)).Select(_ => Fragments[random.Next(Fragments.Length)]));
        return random.Next(4) == 0 ? markdown.ReplaceLineEndings("\r\n") : markdown;
    }

    private static string Describe(string markdown) => "dla dokumentu: " + markdown.Replace("\r", "\\r").Replace("\n", "\\n");
}
