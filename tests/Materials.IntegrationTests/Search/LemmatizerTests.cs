using Materials.Infrastructure.Search.Lemmas;

namespace Materials.IntegrationTests.Search;

/// <summary>Lematyzator słownikowy (D14), rejestr lematyzatorów i budowanie fragmentu — bez kontenerów.</summary>
public class LemmatizerTests
{
    private static readonly ILemmatizer Polish = new LemmatizerRegistry().For(Lang("pl"))!;

    [Theory]
    [InlineData("psa", "pies")]
    [InlineData("snu", "sen")]
    [InlineData("ręce", "ręka")]
    [InlineData("dzieci", "dziecko")]
    [InlineData("ludzie", "człowiek")]
    [InlineData("bezsennością", "bezsenność")]
    [InlineData("PSA", "pies")]
    [InlineData("Ręce", "ręka")]
    public void Inflected_and_irregular_forms_have_their_base_form(string word, string lemma)
        => Polish.Lemmas(word).Should().Contain(lemma);

    [Fact]
    public void Lemmas_are_lower_case_distinct_and_ordered()
    {
        var lemmas = Polish.Lemmas("ludzie");

        lemmas.Should().OnlyContain(l => l == l.ToLowerInvariant());
        lemmas.Should().OnlyHaveUniqueItems();
        lemmas.Should().BeInAscendingOrder(StringComparer.Ordinal);
    }

    [Theory]
    [InlineData("xyzabc")]
    [InlineData("")]
    [InlineData("bezsen")]
    public void Unknown_word_has_no_lemmas(string word) => Polish.Lemmas(word).Should().BeEmpty();

    [Fact]
    public void Abbreviation_readings_are_not_lemmas() => Polish.Lemmas("sen").Should().Equal("sen");

    [Fact]
    public void Language_without_lemmatizer_gets_null()
    {
        var registry = new LemmatizerRegistry();

        registry.For(Lang("en")).Should().BeNull();
        registry.For(Lang("de")).Should().BeNull();
        registry.For(Lang("pl")).Should().BeSameAs(registry.For(Lang("pl")));
    }

    [Fact]
    public async Task Lemmatizer_is_safe_for_concurrent_use()
    {
        var words = new[] { ("psa", "pies"), ("snu", "sen"), ("ręce", "ręka"), ("dzieci", "dziecko"), ("bólu", "ból") };

        var results = await Task.WhenAll(Enumerable.Range(0, 64).Select(i => Task.Run(() =>
        {
            var (word, lemma) = words[i % words.Length];
            return Enumerable.Range(0, 200).All(_ => Polish.Lemmas(word).Contains(lemma));
        }, TestContext.Current.CancellationToken)));

        results.Should().AllBeEquivalentTo(true);
    }

    [Fact]
    public void Lemma_text_replaces_every_word_with_all_its_lemmas_and_keeps_unknown_words()
        => LemmaText.Of("Ludzie bez psa, xyzabc!", Polish).Should().Be("człowiek lud ludzie bez beza pies xyzabc");

    [Fact]
    public void Snippet_marks_the_first_word_whose_lemma_is_in_the_query()
    {
        var snippet = SnippetBuilder.Build("Mamy w domu kota. Pies szczeka, a psy biegają.", ["pies"], Polish);

        snippet.Should().Be("Mamy w domu kota. <em>Pies</em> szczeka, a psy biegają.");
    }

    [Fact]
    public void Snippet_is_cropped_around_the_match()
    {
        var body = string.Join(' ', Enumerable.Repeat("kot", 100)) + " psa " + string.Join(' ', Enumerable.Repeat("kot", 100));

        var snippet = SnippetBuilder.Build(body, ["pies"], Polish, maxLength: 60)!;

        snippet.Should().Contain("<em>psa</em>");
        snippet.Replace("<em>", "").Replace("</em>", "").Length.Should().BeLessThanOrEqualTo(62); // dwa znaki „…”
        snippet.Should().StartWith("…").And.EndWith("…");
    }

    [Fact]
    public void Snippet_escapes_html_in_the_body_text()
    {
        var snippet = SnippetBuilder.Build("A & B <b>pies</b> > C", ["pies"], Polish);

        snippet.Should().Be("A &amp; B &lt;b&gt;<em>pies</em>&lt;/b&gt; &gt; C");
    }

    [Fact]
    public void Snippet_is_null_without_a_matching_word()
        => SnippetBuilder.Build("Tekst o kotach.", ["pies"], Polish).Should().BeNull();

    [Fact]
    public void Snippet_without_lemmatizer_matches_the_word_itself_ignoring_case_and_diacritics()
        => SnippetBuilder.Build("Sleep is GOOD for you.", ["good"], NoLemmatizer.Instance).Should().Be("Sleep is <em>GOOD</em> for you.");
}
