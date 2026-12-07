namespace Media.Domain.Tests;

public sealed class MediaCodeTests
{
    [Fact]
    public void A_new_code_is_22_base62_characters_and_parses_back_to_the_same_id()
    {
        var code = MediaCode.New();

        code.Value.Should().HaveLength(22).And.MatchRegex("^[0-9A-Za-z]{22}$");
        MediaCode.TryParse(code.Value, out var parsed).Should().BeTrue();
        parsed.Should().Be(code);
        MediaCode.FromId(code.Id).Should().Be(code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("1vBzKnY4HTEUe0WykeWiu!")]
    [InlineData("zzzzzzzzzzzzzzzzzzzzzz")]
    public void A_malformed_code_does_not_parse(string? text)
    {
        MediaCode.TryParse(text, out _).Should().BeFalse();
    }

    [Fact]
    public void A_code_from_the_spec_parses()
    {
        MediaCode.TryParse("1vBzKnY4HTEUe0WykeWiuJ", out var code).Should().BeTrue();
        code.Value.Should().Be("1vBzKnY4HTEUe0WykeWiuJ");
    }
}
