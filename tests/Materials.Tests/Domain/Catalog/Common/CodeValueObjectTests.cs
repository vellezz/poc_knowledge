using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Languages;

namespace Materials.Tests.Domain.Catalog.Common;

public class CodeValueObjectTests
{
    [Theory]
    [InlineData("sen", true)]
    [InlineData("Sen", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void A_dictionary_code_is_a_lowercase_code_of_at_most_64_characters(string? value, bool valid)
    {
        DictionaryCode.Create(value).IsSuccess.Should().Be(valid);
        DictionaryCode.Create(new string('a', 64)).IsSuccess.Should().BeTrue();
        var error = DictionaryCode.Create(new string('a', 65)).Failure!.Errors.Should().ContainSingle().Subject;
        (error.Field, error.Code, error.Message).Should().Be(("code", "invalid_value", "Kod musi pasować do ^[a-z0-9-]+$ i mieć najwyżej 64 znaków."));
    }

    [Fact]
    public void A_new_language_code_has_at_most_10_characters()
    {
        LanguageCode.Create("pl").Value.Should().Be(LanguageCode.FromTrusted("pl"));
        LanguageCode.Create(new string('a', 11)).Failure!.Errors.Should().ContainSingle(e => e.Field == "code" && e.Message.Contains("10 znaków"));
    }

    [Theory]
    [InlineData("Polish_100_CI_AI", true)]
    [InlineData("Polish 100", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void A_collation_name_has_the_sql_server_shape(string? value, bool valid)
    {
        Collation.Create(value).IsSuccess.Should().Be(valid);
        Collation.Create(new string('a', Collation.MaxLength + 1)).Failure!.Errors
            .Should().ContainSingle(e => e.Field == "collation" && e.Code == "invalid_value");
    }
}
