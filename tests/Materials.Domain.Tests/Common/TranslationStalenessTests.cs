using Materials.Domain.Common;
using VersionState = Materials.Domain.Common.VersionState;

namespace Materials.Domain.Tests.Common;

public class TranslationStalenessTests
{
    private static readonly Guid Source = Guid.NewGuid();

    private static VersionLineFact Pl(int no, VersionState state, Guid? id = null) => new(id ?? Guid.NewGuid(), Lang("pl"), no, state);

    [Theory]
    [InlineData(VersionState.Published, true)]
    [InlineData(VersionState.Withdrawn, true)]
    [InlineData(VersionState.Draft, false)]
    [InlineData(VersionState.Approved, false)]
    public void A_later_publication_in_the_source_line_makes_the_translation_stale(VersionState state, bool stale)
        => TranslationStaleness.IsStale(Source, [Pl(1, VersionState.Withdrawn, Source), Pl(2, state)]).Should().Be(stale);

    [Fact]
    public void Only_later_versions_of_the_source_language_count()
    {
        VersionLineFact[] facts =
        [
            Pl(2, VersionState.Published, Source),
            Pl(1, VersionState.Withdrawn),
            new(Guid.NewGuid(), Lang("en"), 3, VersionState.Published),
        ];

        TranslationStaleness.IsStale(Source, facts).Should().BeFalse();
    }

    [Fact]
    public void A_version_without_a_known_source_is_never_stale()
    {
        TranslationStaleness.IsStale(null, [Pl(2, VersionState.Published)]).Should().BeFalse();
        TranslationStaleness.IsStale(Guid.NewGuid(), [Pl(2, VersionState.Published)]).Should().BeFalse();
    }
}
