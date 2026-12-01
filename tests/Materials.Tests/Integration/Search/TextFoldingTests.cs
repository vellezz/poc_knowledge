using Materials.Catalog.Infrastructure.Search.Text;

namespace Materials.Tests.Integration.Search;

/// <summary>Sprowadzenie tekstu do postaci bez znaków diakrytycznych (pola <c>*Folded</c> i zapytanie złożone) — bez kontenerów.</summary>
public class TextFoldingTests
{
    [Theory]
    [InlineData("żółw", "zolw")]
    [InlineData("ŻÓŁW", "zolw")]
    [InlineData("Zażółć gęślą jaźń", "zazolc gesla jazn")]
    [InlineData("ĄĆĘŁŃÓŚŹŻ ąćęłńóśźż", "acelnoszz acelnoszz")]
    [InlineData("Bezsenność", "bezsennosc")]
    [InlineData("crème brûlée naïve", "creme brulee naive")]
    [InlineData("a1 - b2, c3!", "a1 - b2, c3!")]
    [InlineData("", "")]
    public void Fold_lower_cases_maps_polish_letters_and_strips_combining_marks(string text, string folded)
        => TextFolding.Fold(text).Should().Be(folded);

    [Fact]
    public void Fold_is_idempotent() => TextFolding.Fold(TextFolding.Fold("Żółć")).Should().Be("zolc");
}
