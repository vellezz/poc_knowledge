using Bff.Experience.Shared.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace Bff.Tests.Http;

/// <summary>Ścisłe reguły <c>Accept-Language</c> BFF-a (dawne reguły serwisu) bez serwisu: co jest kodem, a co nie.</summary>
public class AcceptLanguageResolutionTests
{
    private static string? Resolve(params string[] values)
    {
        IHeaderDictionary headers = new HeaderDictionary();
        if (values.Length > 0)
            headers.AcceptLanguage = new StringValues(values);
        return AcceptLanguage.Resolve(headers);
    }

    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("pt-br")]
    [InlineData("x1")]
    [InlineData("abcdefghij")]
    public void A_single_lower_case_code_is_the_language(string value) => Resolve(value).Should().Be(value);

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
    public void Anything_else_is_no_language(string value) => Resolve(value).Should().BeNull();

    [Fact]
    public void No_header_or_two_headers_is_no_language()
    {
        Resolve().Should().BeNull();
        Resolve("pl", "en").Should().BeNull();
    }
}
