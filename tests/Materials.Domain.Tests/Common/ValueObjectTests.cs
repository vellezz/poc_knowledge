using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;

namespace Materials.Domain.Tests.Common;

public class ValueObjectTests
{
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
        VersionNo.After(VersionNo.FromStored(4)).Value.Should().Be(5);
        var zero = () => VersionNo.FromStored(0);
        zero.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void A_language_code_cannot_be_blank()
    {
        var blank = () => LanguageCode.FromStored("");
        blank.Should().Throw<ArgumentException>();
        Lang("pl").Should().Be(Lang("pl"));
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
