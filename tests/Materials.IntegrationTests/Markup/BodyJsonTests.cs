using System.Text.Json.Nodes;
using Materials.Domain.Markup;
using Materials.Domain.Tests.Markup;
using Materials.Infrastructure.Markup;

namespace Materials.IntegrationTests.Markup;

public class BodyJsonTests
{
    private static readonly string[] AllBlockTypes =
    [
        "heading", "paragraph", "list", "quote", "image", "divider", "table",
        "callout", "steps", "takeaways", "checklist", "expandable", "faq", "gallery",
        "video", "audio", "stat", "attachment", "content", "link", "embed",
    ];

    private static string ReadExpectedSampleJson() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "sample.body.json"));

    private static JsonNode FirstBlock(string markdown)
    {
        var result = TestMarkup.Process(markdown);
        result.Errors.Should().BeEmpty();
        return JsonNode.Parse(result.BodyJson)!["blocks"]![0]!;
    }

    [Fact]
    public void Sample_body_json_matches_the_expected_file()
    {
        var actual = TestMarkup.Process(ValidationTests.ReadSample()).BodyJson;

        var expected = ReadExpectedSampleJson();
        JsonNode.DeepEquals(JsonNode.Parse(actual), JsonNode.Parse(expected))
            .Should().BeTrue($"BodyJson ma być zgodny z Samples/sample.body.json, a jest:\n{actual}");
    }

    [Fact]
    public void Expected_sample_has_exactly_the_21_block_types()
    {
        var types = new HashSet<string>(StringComparer.Ordinal);
        CollectTypes(JsonNode.Parse(ReadExpectedSampleJson())!, types);

        types.Should().HaveCount(21).And.BeEquivalentTo(AllBlockTypes);
    }

    private static void CollectTypes(JsonNode node, HashSet<string> types)
    {
        switch (node)
        {
            case JsonObject obj:
                if (obj["type"] is JsonValue type)
                {
                    types.Add(type.GetValue<string>());
                }

                foreach (var (_, child) in obj)
                {
                    if (child is not null)
                    {
                        CollectTypes(child, types);
                    }
                }

                break;
            case JsonArray array:
                foreach (var child in array)
                {
                    if (child is not null)
                    {
                        CollectTypes(child, types);
                    }
                }

                break;
        }
    }

    [Fact]
    public void Json_is_compact_camel_case_with_readable_polish_letters_and_fixed_property_order()
    {
        var result = TestMarkup.Process("## Wstęp {#a}\n\nZażółć **gęślą** jaźń.\n\n:::callout{#c variant=tip}\nX\n:::");

        result.BodyJson.Should().Be(
            "{\"schemaVersion\":1,\"blocks\":["
            + "{\"type\":\"heading\",\"id\":\"a\",\"level\":2,\"text\":\"Wstęp\",\"fallbackText\":\"Wstęp\"},"
            + "{\"type\":\"paragraph\",\"spans\":[{\"text\":\"Zażółć \"},{\"text\":\"gęślą\",\"bold\":true},{\"text\":\" jaźń.\"}],\"fallbackText\":\"Zażółć gęślą jaźń.\"},"
            + "{\"type\":\"callout\",\"id\":\"c\",\"variant\":\"tip\",\"blocks\":[{\"type\":\"paragraph\",\"spans\":[{\"text\":\"X\"}],\"fallbackText\":\"X\"}],\"fallbackText\":\"X\"}"
            + "]}");
    }

    [Fact]
    public void Unordered_list_keeps_ordered_false()
    {
        FirstBlock("- a").ToJsonString().Should().Contain("\"ordered\":false");
    }

    [Fact]
    public void Empty_input_gives_an_empty_block_list()
    {
        var result = TestMarkup.Process("");

        result.IsValid.Should().BeTrue();
        result.BodyJson.Should().Be("{\"schemaVersion\":1,\"blocks\":[]}");
        result.BodyText.Should().BeEmpty();
        result.Markdown.Should().BeEmpty();
    }

    [Fact]
    public void Link_to_a_place_in_the_text_carries_its_id()
        => JsonNode.DeepEquals(FirstBlock("[dalej](#cel)\n\n## Cel {#cel}")["spans"], JsonNode.Parse("""[{"text":"dalej","link":{"kind":"place","target":"cel"}}]"""))
            .Should().BeTrue();

    [Theory]
    [InlineData("a *b* c", """[{"text":"a "},{"text":"b","italic":true},{"text":" c"}]""")]
    [InlineData("**a *b***", """[{"text":"a ","bold":true},{"text":"b","bold":true,"italic":true}]""")]
    [InlineData("***a***", """[{"text":"a","bold":true,"italic":true}]""")]
    [InlineData("a\nb", """[{"text":"a b"}]""")]
    [InlineData("a  \nb", """[{"text":"a\nb"}]""")]
    [InlineData("**a**[b](term:sen)**c**", """[{"text":"a","bold":true},{"text":"b","link":{"kind":"term","target":"sen"}},{"text":"c","bold":true}]""")]
    [InlineData($"[**a** b](content:{SampleIds.ContentA}) [c](https://example.org/a?b=1)", $$$"""[{"text":"a","bold":true,"link":{"kind":"content","target":"{{{SampleIds.ContentA}}}"}},{"text":" b","link":{"kind":"content","target":"{{{SampleIds.ContentA}}}"}},{"text":" "},{"text":"c","link":{"kind":"url","target":"https://example.org/a?b=1"}}]""")]
    [InlineData("[1](cite:z1)", """[{"text":"1","link":{"kind":"cite","target":"z1"}}]""")]
    [InlineData("Przedział [0, 1) jest", """[{"text":"Przedział [0, 1) jest"}]""")]
    [InlineData("Tekst [ otwarty i **b**", """[{"text":"Tekst [ otwarty i "},{"text":"b","bold":true}]""")]
    [InlineData("Tekst \\[a\\] dalej", """[{"text":"Tekst [a] dalej"}]""")]
    public void Paragraph_spans(string markdown, string expectedSpans)
    {
        var spans = FirstBlock(markdown)["spans"]!;

        JsonNode.DeepEquals(spans, JsonNode.Parse(expectedSpans)).Should().BeTrue(spans.ToJsonString());
    }

    public static TheoryData<string, string> FallbackCases() => new()
    {
        { "## Nagłówek {#a}", "Nagłówek" },
        { "Tekst **gruby** i [link](https://example.org).", "Tekst gruby i link." },
        { "- a\n    - b\n- c", "• a\n  • b\n• c" },
        { "1. a\n2. b", "1. a\n2. b" },
        { "> Cytat", "Cytat" },
        { ":::quote{#q}\nCytat\n:::", "Cytat" },
        { ":::quote{#q author=Jan}\nCytat\n:::", "Cytat\n— Jan" },
        { ":::quote{#q author=Jan source=Księga variant=pull}\nCytat\n:::", "Cytat\n— Jan, Księga" },
        { $"![Alt](media:{SampleIds.Id1} \"Podpis\")", "Podpis" },
        { $"![Alt](media:{SampleIds.Id1})", "Alt" },
        { "---", "" },
        { "| a | b |\n| --- | --- |\n| 1 | 2 |", "a | b\n1 | 2" },
        { ":::callout{#c variant=info title=Uwaga}\nTekst.\n\n- p\n:::", "Uwaga\nTekst.\n• p" },
        { ":::callout{#c variant=info}\nTekst.\n:::", "Tekst." },
        { ":::steps{#k title=Kroki}\n1. Raz\n2. Dwa\n:::", "Kroki\n1. Raz\n2. Dwa" },
        { ":::steps{#k}\n1. Raz\n:::", "1. Raz" },
        { ":::takeaways{#t}\n- A\n- B\n:::", "• A\n• B" },
        { ":::checklist{#l title=Lista}\n- [ ] A {#i1}\n:::", "Lista\n• A" },
        { ":::expandable{#x title=Więcej}\nTekst.\n:::", "Więcej\nTekst." },
        { ":::faq{#f}\n### P1 {#p1}\nO1\n\n### P2 {#p2}\n- a\n:::", "P1\nO1\n\nP2\n• a" },
        { $":::gallery{{#g}}\n![Alt 1](media:{SampleIds.Id1} \"Podpis 1\")\n![Alt 2](media:{SampleIds.Id2})\n:::", "Podpis 1\nAlt 2" },
        { $":::video{{#v media={SampleIds.Id1} title=Film}}\n:::", "Film" },
        { $":::video{{#v media={SampleIds.Id1}}}\n:::", "" },
        { $":::audio{{#a media={SampleIds.Id1} title=Nagranie}}\n:::", "Nagranie" },
        { ":::stat{#s value=\"7 h\" label=snu}\n:::", "7 h — snu" },
        { $":::attachment{{#z media={SampleIds.Id1} label=Pobierz}}\n:::", "Pobierz" },
        { $":::content{{#m code={SampleIds.ContentA}}}\n:::", "" },
        { ":::link{#n url=https://example.org title=Strona}\n:::", "Strona (https://example.org)" },
        { $":::embed{{#e kind=quiz code={SampleIds.Id1}}}\n:::", "" },
    };

    [Theory]
    [MemberData(nameof(FallbackCases))]
    public void Every_block_has_its_fallback_text(string markdown, string expected)
    {
        FirstBlock(markdown)["fallbackText"]!.GetValue<string>().Should().Be(expected);
    }

    public static TheoryData<string, string> ListNumberingCases() => new()
    {
        {
            "- a\n    1. b\n    2. c\n- d",
            """{"type":"list","ordered":false,"items":[{"spans":[{"text":"a"}],"items":[{"spans":[{"text":"b"}]},{"spans":[{"text":"c"}]}],"itemsOrdered":true},{"spans":[{"text":"d"}]}],"fallbackText":"• a\n  1. b\n  2. c\n• d"}"""
        },
        {
            "3. a\n4. b",
            """{"type":"list","ordered":true,"start":3,"items":[{"spans":[{"text":"a"}]},{"spans":[{"text":"b"}]}],"fallbackText":"3. a\n4. b"}"""
        },
        {
            "1. a\n\n    2. b\n    3. c", // lista od 2 nie przerywa akapitu (CommonMark), więc przed nią pusta linia
            """{"type":"list","ordered":true,"items":[{"spans":[{"text":"a"}],"items":[{"spans":[{"text":"b"}]},{"spans":[{"text":"c"}]}],"itemsOrdered":true,"itemsStart":2}],"fallbackText":"1. a\n  2. b\n  3. c"}"""
        },
        {
            "1. a\n    - b",
            """{"type":"list","ordered":true,"items":[{"spans":[{"text":"a"}],"items":[{"spans":[{"text":"b"}]}]}],"fallbackText":"1. a\n  • b"}"""
        },
        {
            ":::steps{#k}\n2. Dwa\n3. Trzy\n:::",
            """{"type":"steps","id":"k","start":2,"items":[{"spans":[{"text":"Dwa"}]},{"spans":[{"text":"Trzy"}]}],"fallbackText":"2. Dwa\n3. Trzy"}"""
        },
    };

    [Theory]
    [MemberData(nameof(ListNumberingCases))]
    public void List_numbering_and_nested_list_kind_are_kept(string markdown, string expectedBlock)
    {
        var block = FirstBlock(markdown);

        block.ToJsonString().Should().Be(JsonNode.Parse(expectedBlock)!.ToJsonString());
    }

    [Fact]
    public void Body_text_uses_the_real_item_numbers()
    {
        TestMarkup.Process("3. a\n4. b\n\n    2. c").BodyText.Should().Be("3. a\n4. b\n  2. c");
    }

    [Fact]
    public void Blocks_inside_containers_carry_their_own_fallback_text()
    {
        var faq = FirstBlock(":::faq{#f}\n### P {#p}\nOdpowiedź.\n\n- a\n:::");

        var inner = faq["items"]![0]!["blocks"]!.AsArray();
        inner.Select(b => b!["fallbackText"]!.GetValue<string>()).Should().Equal("Odpowiedź.", "• a");
    }

    [Fact]
    public void Step_may_carry_an_image()
    {
        var steps = FirstBlock($":::steps{{#k}}\n1. Krok\n   ![Obraz](media:{SampleIds.Id1} \"Podpis\")\n2. Dalej\n:::");

        var item = steps["items"]![0]!;
        JsonNode.DeepEquals(item, JsonNode.Parse($$$"""{"spans":[{"text":"Krok"}],"image":{"media":"{{{SampleIds.Id1}}}","alt":"Obraz","caption":"Podpis"}}"""))
            .Should().BeTrue(item.ToJsonString());
    }

    [Fact]
    public void Invalid_input_gives_unchanged_markdown_and_empty_outputs()
    {
        const string markdown = "## Bez id\n\n# Tytuł\n\n[x](term:sen)";

        var result = TestMarkup.Process(markdown);

        result.IsValid.Should().BeFalse();
        result.Markdown.Should().Be(markdown);
        result.BodyJson.Should().BeEmpty();
        result.BodyText.Should().BeEmpty();
        result.References.Should().BeEmpty();
        result.Citations.Should().BeEmpty();
        result.MediaIds.Should().BeEmpty();
        result.ChecklistItems.Should().BeEmpty();
    }
}
