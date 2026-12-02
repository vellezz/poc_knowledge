using System.Security.Cryptography;
using System.Text;
using Bff.Experience.Shared.Http;
using Microsoft.Extensions.Primitives;

namespace Bff.Tests.Http;

/// <summary>ETag BFF-a bez serwisu: postać tagu i dopasowanie <c>If-None-Match</c> (jak dawne <c>ReaderResponses</c>).</summary>
public class ReaderETagMatchingTests
{
    private const string Tag = "\"0123456789abcdef0123456789abcdef\"";

    [Fact]
    public void The_tag_is_the_first_16_bytes_of_the_sha256_of_the_body_in_lower_hex_and_quotes()
    {
        var body = Encoding.UTF8.GetBytes("{\"a\":1}");
        ReaderETag.Compute(body).Should().Be($"\"{Convert.ToHexStringLower(SHA256.HashData(body))[..32]}\"");
        ReaderETag.Compute(body).Should().MatchRegex("^\"[0-9a-f]{32}\"$");
        ReaderETag.Compute(Encoding.UTF8.GetBytes("{\"a\":2}")).Should().NotBe(ReaderETag.Compute(body));
    }

    [Theory]
    [InlineData(Tag)]
    [InlineData("W/" + Tag)]
    [InlineData("*")]
    [InlineData("\"inny\", " + Tag)]
    public void A_matching_if_none_match_matches(string ifNoneMatch) => ReaderETag.Matches(new StringValues(ifNoneMatch), Tag).Should().BeTrue();

    [Theory]
    [InlineData("\"inny\"")]
    [InlineData("0123456789abcdef0123456789abcdef")]
    [InlineData("")]
    public void Anything_else_does_not(string ifNoneMatch) => ReaderETag.Matches(new StringValues(ifNoneMatch), Tag).Should().BeFalse();

    [Fact]
    public void No_header_does_not_match() => ReaderETag.Matches(StringValues.Empty, Tag).Should().BeFalse();
}
