using Bff.Common.Http;

namespace Bff.Common.Tests;

/// <summary>Ścisłe reguły <c>Accept-Language</c> BFF-a: co jest kodem języka, a co daje pusty kod (400 od serwisu).</summary>
public class RequestLanguageTests
{
    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    [InlineData("pt-br")]
    [InlineData("x1")]
    [InlineData("abcdefghij")]
    public void A_single_lower_case_code_is_the_language(string value) => RequestLanguage.FromAcceptLanguage(value).Should().Be(value);

    [Theory]
    [InlineData("pl, en")]
    [InlineData("pl,en")]
    [InlineData("pl;q=0.9")]
    [InlineData("pl-PL")]
    [InlineData("PL")]
    [InlineData("*")]
    [InlineData("")]
    [InlineData(" pl")]
    [InlineData("abcdefghijk")]
    [InlineData("pl_PL")]
    [InlineData(null)]
    public void Anything_else_is_an_empty_language(string? value) => RequestLanguage.FromAcceptLanguage(value).Should().BeEmpty();
}
