using Materials.Domain.Codes;

namespace Materials.Domain.Tests.Common;

public class ExperienceAndLanguageCodeTests
{
    [Theory]
    [InlineData("mental", true)]
    [InlineData("dieta-2", true)]
    [InlineData("Mental", false)]
    [InlineData("mental ", false)]
    [InlineData("mental,fizjo", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void An_experience_code_is_a_lowercase_code_of_at_most_64_characters(string? value, bool valid)
    {
        ExperienceCode.Create(value).IsSuccess.Should().Be(valid);
        ExperienceCode.Create(new string('a', ExperienceCode.MaxLength)).IsSuccess.Should().BeTrue();
        var error = ExperienceCode.Create(new string('a', ExperienceCode.MaxLength + 1), "experience").Failure!.Errors.Should().ContainSingle().Subject;
        (error.Field, error.Code).Should().Be(("experience", "invalid_value"));
    }

    [Theory]
    [InlineData("pl", true)]
    [InlineData("pt-br", true)]
    [InlineData("PL", false)]
    [InlineData("pl-PL", false)]
    [InlineData("pl;q=0.9", false)]
    [InlineData("*", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void A_language_code_is_a_lowercase_code_of_at_most_10_characters(string? value, bool valid)
        => LanguageCode.Create(value).IsSuccess.Should().Be(valid);

    [Fact]
    public void Codes_are_equal_by_their_exact_text()
    {
        ExperienceCode.Create("mental").Value.Should().Be(ExperienceCode.FromTrusted("mental"));
        ExperienceCode.Create("mental").Value.Should().NotBe(ExperienceCode.Create("fizjo").Value);
        LanguageCode.Create("pl").Value.Should().Be(LanguageCode.FromTrusted("pl"));
        new HashSet<ExperienceCode> { Exp("mental"), Exp("mental") }.Should().ContainSingle();
    }

    [Fact]
    public void A_code_prints_as_its_text()
    {
        Exp("mental").ToString().Should().Be("mental");
        Lang("pl").ToString().Should().Be("pl");
    }

    [Fact]
    public void A_stored_code_must_not_be_empty()
    {
        FluentActions.Invoking(() => ExperienceCode.FromTrusted("")).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => LanguageCode.FromTrusted(" ")).Should().Throw<ArgumentException>();
    }
}
