using Materials.Catalog.Domain.Common;
using VersionState = Materials.Catalog.Domain.Common.VersionState;

namespace Materials.Tests.Domain.Catalog.Common;

/// <summary>D7: tłumaczenie jest nieaktualne, gdy w linii źródła jest późniejsza opublikowana (lub wycofana) zmiana istotna.</summary>
public class TranslationStalenessTests
{
    private static readonly Guid Source = Guid.NewGuid();

    private static VersionLineFact Pl(int no, VersionState state, bool major, Guid? id = null) => new(id ?? Guid.NewGuid(), "pl", no, state, major);

    [Theory]
    [InlineData(VersionState.Published, true, true)]
    [InlineData(VersionState.Withdrawn, true, true)]
    [InlineData(VersionState.Published, false, false)]
    [InlineData(VersionState.Draft, true, false)]
    [InlineData(VersionState.Approved, true, false)]
    public void A_later_major_change_in_the_source_line_makes_the_translation_stale(VersionState state, bool major, bool stale)
        => TranslationStaleness.IsStale(Source, [Pl(1, VersionState.Withdrawn, false, Source), Pl(2, state, major)]).Should().Be(stale);

    [Fact]
    public void Only_later_versions_of_the_source_language_count()
    {
        VersionLineFact[] facts =
        [
            Pl(2, VersionState.Published, false, Source),
            Pl(1, VersionState.Withdrawn, true),
            new(Guid.NewGuid(), "en", 3, VersionState.Published, true),
        ];

        TranslationStaleness.IsStale(Source, facts).Should().BeFalse();
    }

    [Fact]
    public void A_version_without_a_known_source_is_never_stale()
    {
        TranslationStaleness.IsStale(null, [Pl(2, VersionState.Published, true)]).Should().BeFalse();
        TranslationStaleness.IsStale(Guid.NewGuid(), [Pl(2, VersionState.Published, true)]).Should().BeFalse();
    }
}
