using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;

namespace Materials.Tests.Domain.Catalog.Common;

public class ValueObjectTests
{
    [Theory]
    [InlineData("sen", true)]
    [InlineData("rytm-dobowy-2", true)]
    [InlineData("Sen", false)]
    [InlineData("sen dobry", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void A_slug_is_a_lowercase_code(string? value, bool valid)
    {
        var slug = Slug.Create(value);
        slug.IsSuccess.Should().Be(valid);
        if (valid)
        {
            slug.Value.Value.Should().Be(value);
        }
        else
        {
            slug.Failure!.Errors.Should().ContainSingle(e => e.Field == "slug" && e.Code == CatalogErrorCodes.InvalidValue);
        }
    }

    [Fact]
    public void A_slug_has_at_most_200_characters()
    {
        Slug.Create(new string('a', 200)).IsSuccess.Should().BeTrue();
        Slug.Create(new string('a', 201)).IsSuccess.Should().BeFalse();
    }

    [Fact]
    public void Codes_share_one_format_with_a_default_limit_of_64()
    {
        CodeFormat.IsWellFormed(new string('a', 64)).Should().BeTrue();
        CodeFormat.IsWellFormed(new string('a', 65)).Should().BeFalse();
    }

    [Fact]
    public void Version_numbers_start_at_one_and_follow_the_highest()
    {
        VersionNo.After(null).Should().Be(VersionNo.First);
        VersionNo.After(VersionNo.FromTrusted(4)).Value.Should().Be(5);
        var zero = () => VersionNo.FromTrusted(0);
        zero.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void A_language_code_cannot_be_blank()
    {
        var blank = () => LanguageCode.FromTrusted(" ");
        blank.Should().Throw<ArgumentException>();
        LanguageCode.FromTrusted("pl").Should().Be(LanguageCode.FromTrusted("pl"));
    }

    [Fact]
    public void Typed_ids_are_version_7_and_compare_by_value()
    {
        var id = ContentId.New();

        id.Value.Version.Should().Be(7);
        ContentId.From(id.Value).Should().Be(id);
        ContentVersionId.From(id.Value).Value.Should().Be(id.Value);
    }
}
