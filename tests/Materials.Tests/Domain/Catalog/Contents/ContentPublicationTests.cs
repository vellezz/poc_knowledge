using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Domain.ContentVersions.Events;
using Materials.Catalog.Domain.Workflow;
using Materials.Catalog.Domain.Workflow.Events;
using Materials.Shared.Domain;
using static Materials.Tests.Domain.Catalog.CatalogSamples;
using PersonRole = Materials.Catalog.Domain.Common.PersonRole;
using VersionState = Materials.Catalog.Domain.Common.VersionState;

namespace Materials.Tests.Domain.Catalog.Contents;

/// <summary>
/// Usługa domenowa publikacji na atrapach portów: żywy materiał, istnienie wskazanych kodów w chwili publikacji,
/// zastąpienie poprzedniej opublikowanej wersji linii i związanie zapisu z niezmienionym materiałem.
/// </summary>
public class ContentPublicationTests
{
    private readonly FakeContents _contents = new();
    private readonly FakeVersions _versions = new();
    private readonly FakeDirectory _directory = new();
    private readonly EditorialActor _editor = new("redaktor-1", [EditorialPermission.Write, EditorialPermission.Publish]);

    private ContentPublication Publication => new(_contents, _versions, _directory);

    private Content AddContent(string slug = "sen")
    {
        var content = NewContent(slug);
        _contents.Items.Add(content);
        return content;
    }

    private ContentVersion AddVersion(Content content, VersionState state, ContentRevision? revision = null, string markdown = "Treść.", LanguageCode? language = null)
    {
        var version = Draft(content, language);
        version.Revise(revision ?? Publishable(), Processed(markdown));
        version.MoveTo(content, state);
        _versions.Items.Add(version);
        return version;
    }

    private Task<Result<Done>> PublishAsync(ContentVersion version, EditorialActor? actor = null)
        => Publication.PublishAsync(version, actor ?? _editor, null, T0.AddDays(1), TestContext.Current.CancellationToken);

    [Fact]
    public async Task Publishing_the_first_version_of_a_line_publishes_it_and_ties_the_save_to_the_unchanged_content()
    {
        var content = AddContent();
        var version = AddVersion(content, VersionState.Approved);

        (await PublishAsync(version)).IsSuccess.Should().BeTrue();

        (version.State, version.PublishedAt).Should().Be((VersionState.Published, (DateTimeOffset?)T0.AddDays(1)));
        version.DomainEvents.OfType<ContentVersionPublished>().Should().ContainSingle();
        _contents.RequiredUnchanged.Should().Equal(content);
    }

    [Fact]
    public async Task The_previously_published_version_of_the_line_is_superseded_and_other_languages_are_left_alone()
    {
        var content = AddContent();
        var previous = AddVersion(content, VersionState.Published);
        var english = AddVersion(content, VersionState.Published, language: En);
        var version = AddVersion(content, VersionState.Approved);

        (await PublishAsync(version)).IsSuccess.Should().BeTrue();

        (previous.State, version.State, english.State).Should().Be((VersionState.Withdrawn, VersionState.Published, VersionState.Published));
        previous.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<VersionStateChanged>()
            .Which.Should().BeEquivalentTo(new { UserId = "redaktor-1", Comment = WorkflowComments.Superseded, To = VersionState.Withdrawn });
        english.DomainEvents.Should().BeEmpty();
        _versions.Items.Count(v => v.ContentId == content.Id && v.Language == Pl && v.State == VersionState.Published).Should().Be(1);
    }

    [Fact]
    public async Task A_version_of_a_deleted_content_is_not_found_and_nothing_changes()
    {
        var content = NewContent();
        var previous = AddVersion(content, VersionState.Published);
        var version = AddVersion(content, VersionState.Approved);

        var result = await PublishAsync(version);

        result.Failure!.Kind.Should().Be(FailureKind.NotFound);
        (previous.State, version.State).Should().Be((VersionState.Published, VersionState.Approved));
        _contents.RequiredUnchanged.Should().BeEmpty();
    }

    [Fact]
    public async Task A_refused_publication_supersedes_nothing()
    {
        var content = AddContent();
        var previous = AddVersion(content, VersionState.Published);
        var version = AddVersion(content, VersionState.Approved);

        var result = await PublishAsync(version, new EditorialActor("autor-1", [EditorialPermission.Write]));

        result.Failure!.Kind.Should().Be(FailureKind.Forbidden);
        (previous.State, version.State).Should().Be((VersionState.Published, VersionState.Approved));
        previous.DomainEvents.Should().BeEmpty();
        _contents.RequiredUnchanged.Should().BeEmpty();
    }

    [Fact]
    public async Task Everything_the_version_points_to_must_exist_at_publication_time()
    {
        var content = AddContent();
        _directory.ContentSlugs.Add("drzemki");
        _directory.Terms.Add("melatonina");
        _directory.People.Add("anna");
        var revision = Publishable() with { Tags = ["sen"], Persons = [new PersonCredit("anna", PersonRole.Author)] };
        var version = AddVersion(content, VersionState.Approved, revision,
            "Za sen odpowiada [melatonina](term:melatonina).\n\nZobacz [drzemki](content:drzemki).\n");

        (await PublishAsync(version)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task References_that_no_longer_exist_block_the_publication_with_the_list_of_what_is_missing()
    {
        var content = AddContent();
        var previous = AddVersion(content, VersionState.Published);
        var revision = Publishable() with { Tags = ["sen"], Persons = [new PersonCredit("anna", PersonRole.Author)] };
        var version = AddVersion(content, VersionState.Approved, revision,
            "Za sen odpowiada [melatonina](term:melatonina).\n\nZobacz [drzemki](content:drzemki).\n");
        _directory.Experiences.Clear();
        _directory.Tags.Clear();

        var result = await PublishAsync(version);

        result.Failure!.Kind.Should().Be(FailureKind.Conflict);
        result.Failure.Code.Should().Be("broken_reference");
        result.Failure.Errors.Should().BeEquivalentTo(
        [
            new ValidationError("unknown_term", "Pojęcie 'melatonina' nie istnieje.", Line: 1),
            new ValidationError("unknown_content", "Materiał 'drzemki' nie istnieje.", Line: 3),
            ValidationError.ForField("experiences[0]", "unknown_experience", "Experience 'mental' nie istnieje w języku 'pl'."),
            ValidationError.ForField("tags[0]", "unknown_tag", "Tag 'sen' nie istnieje w języku 'pl'."),
            ValidationError.ForField("persons[0].personCode", "unknown_person", "Osoba 'anna' nie istnieje w języku 'pl'."),
        ], options => options.WithStrictOrdering());
        (previous.State, version.State).Should().Be((VersionState.Published, VersionState.Approved));
        version.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public async Task The_guards_of_the_version_itself_come_before_the_references()
    {
        var content = AddContent();
        var version = AddVersion(content, VersionState.Approved, Publishable() with { Experiences = [], Tags = ["nieznany"] });
        _directory.Tags.Clear();

        (await PublishAsync(version)).Failure!.Code.Should().Be("experience_required");
    }

    private sealed class FakeContents : IContentRepository
    {
        public List<Content> Items { get; } = [];

        public List<Content> RequiredUnchanged { get; } = [];

        public Task<Content?> GetAsync(ContentId id, CancellationToken ct)
            => Task.FromResult(Items.SingleOrDefault(c => c.Id == id && !c.IsDeleted));

        public void RequireUnchangedOnSave(Content content) => RequiredUnchanged.Add(content);

        public Task<Content?> FindAsync(ContentId id, CancellationToken ct) => throw new NotSupportedException();

        public Task<bool> ExistsAsync(ContentId id, CancellationToken ct) => throw new NotSupportedException();

        public Task<bool> SlugExistsAsync(Slug slug, CancellationToken ct) => throw new NotSupportedException();

        public void Add(Content parent) => throw new NotSupportedException();

        public Task<bool> TouchAsync(ContentId id, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();

        public Task<bool> LockSharedAsync(ContentId id, CancellationToken ct) => throw new NotSupportedException();

        public Task<bool> TryClaimDeletionAsync(ContentId id, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();

        public Task<ContentUsage> FindUsageAsync(ContentId id, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class FakeVersions : IContentVersionRepository
    {
        public List<ContentVersion> Items { get; } = [];

        public Task<ContentVersion?> GetAsync(ContentVersionId id, CancellationToken ct) => Task.FromResult(Items.SingleOrDefault(v => v.Id == id));

        public Task<ContentVersion?> FindPublishedAsync(ContentId contentId, LanguageCode language, CancellationToken ct)
            => Task.FromResult(Items.SingleOrDefault(v => v.ContentId == contentId && v.Language == language && v.State == VersionState.Published));

        public Task<IReadOnlySet<Guid>> PublishedInAsync(IReadOnlyCollection<Guid> contentIds, LanguageCode language, CancellationToken ct) => throw new NotSupportedException();

        public Task<ContentVersion?> FindAsync(ContentVersionId id, CancellationToken ct) => throw new NotSupportedException();

        public Task<ContentVersion?> FindForRevisionAsync(ContentVersionId id, CancellationToken ct) => throw new NotSupportedException();

        public Task<bool> AnyInLineAsync(ContentId parentId, LanguageCode language, IReadOnlyCollection<VersionState> states, CancellationToken ct) => throw new NotSupportedException();

        public Task<VersionNo?> HighestVersionNoAsync(ContentId parentId, LanguageCode language, CancellationToken ct) => throw new NotSupportedException();

        public void Add(ContentVersion version) => throw new NotSupportedException();

        public Task<bool> TryClaimDraftAsync(ContentVersion version, byte[] expectedRowVersion, CancellationToken ct) => throw new NotSupportedException();

        public Task<bool> TryClaimTransitionAsync(ContentVersion version, WorkflowStep step, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();

        public Task<VersionState?> FindStateAsync(ContentVersionId id, CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<ContentVersionId>?> SupersedePublishedAsync(ContentVersion publishing, CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<PublishedVersion<ContentVersionId>>?> WithdrawPublishedAsync(ContentId parentId, CancellationToken ct) => throw new NotSupportedException();

        public Task<VersionStamp> ReadStampAsync(ContentVersionId id, CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<VersionLineFact>> LineFactsAsync(ContentId parentId, CancellationToken ct) => throw new NotSupportedException();
    }

    /// <summary>Słowniki w pamięci; domyślnie znają to, czego używa <see cref="Publishable"/>.</summary>
    private sealed class FakeDirectory : IReferenceDirectory
    {
        public HashSet<string> Experiences { get; } = new(StringComparer.OrdinalIgnoreCase) { "mental" };

        public HashSet<string> Tags { get; } = new(StringComparer.OrdinalIgnoreCase) { "sen" };

        public HashSet<string> People { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> Terms { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> ContentSlugs { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Task<LanguageCode?> FindLanguageAsync(string code, CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlySet<string>> ExistingExperiencesAsync(IReadOnlyCollection<string> codes, CancellationToken ct) => Known(Experiences, codes);

        public Task<IReadOnlySet<string>> ExistingTagsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct) => Known(Tags, codes);

        public Task<IReadOnlySet<string>> ExistingPersonsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct) => Known(People, codes);

        public Task<IReadOnlySet<string>> ExistingTermsAsync(LanguageCode language, IReadOnlyCollection<string> codes, CancellationToken ct) => Known(Terms, codes);

        public Task<IReadOnlySet<string>> ExistingContentSlugsAsync(IReadOnlyCollection<string> slugs, CancellationToken ct) => Known(ContentSlugs, slugs);

        public Task<IReadOnlySet<Guid>> ExistingContentsAsync(IReadOnlyCollection<Guid> contentIds, CancellationToken ct) => throw new NotSupportedException();

        private static Task<IReadOnlySet<string>> Known(HashSet<string> known, IReadOnlyCollection<string> asked)
            => Task.FromResult<IReadOnlySet<string>>(asked.Where(known.Contains).ToHashSet(StringComparer.OrdinalIgnoreCase));
    }
}
