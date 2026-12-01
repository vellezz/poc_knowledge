using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Domain.Markup;
using Materials.Shared.Domain;
using static Materials.Tests.Domain.Catalog.CatalogSamples;
using ReferenceKind = Materials.Catalog.Domain.Common.ReferenceKind;
using ReferenceRole = Materials.Catalog.Domain.Common.ReferenceRole;

namespace Materials.Tests.Domain.Catalog.Contents;

/// <summary>Blokady publikacji wersji materiału w kolejności: experience, warunek ukończenia, treść, kody.</summary>
public class ContentPublicationGuardsTests
{
    private static ContentVersion Revised(ContentRevision revision, string markdown = "Treść.")
    {
        var version = Draft(NewContent());
        version.Revise(revision, Processed(markdown));
        return version;
    }

    [Fact]
    public void Experience_is_required_first()
        => ContentPublicationGuards.CheckVersion(Revised(Publishable() with { Experiences = [], Completion = CompletionRule.None }))
            .Failure!.Code.Should().Be("experience_required");

    [Fact]
    public void A_completion_condition_is_required()
        => ContentPublicationGuards.CheckVersion(Revised(Publishable() with { Completion = CompletionRule.None }))
            .Failure!.Code.Should().Be("completion_condition_required");

    [Fact]
    public void A_quiz_required_for_completion_is_a_completion_condition()
    {
        var version = Revised(Publishable() with
        {
            Completion = CompletionRule.None,
            FollowUps = [new FollowUpEntry(ReferenceKind.Quiz, Quiz, null, ReferenceRole.Checks, true)],
            RequiredQuizIds = new HashSet<Guid> { Quiz },
        });

        ContentPublicationGuards.CheckVersion(version).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void A_publishable_version_yields_its_processed_body_for_the_reference_checks()
    {
        var result = ContentPublicationGuards.CheckVersion(Revised(Publishable(), $"Zobacz [x](content:drzemki)."));

        result.Value.References.Should().ContainSingle(r => r.Kind == "content" && r.Code == "drzemki");
    }

    [Fact]
    public void Broken_references_block_publication_with_their_errors()
    {
        ContentPublicationGuards.CheckReferences([]).IsSuccess.Should().BeTrue();

        var errors = new[] { new ValidationError("unknown_term", "Pojęcie 'x' nie istnieje.", 1) };
        var result = ContentPublicationGuards.CheckReferences(errors);

        result.Failure!.Code.Should().Be("broken_reference");
        result.Failure.Kind.Should().Be(FailureKind.Conflict);
        result.Failure.Errors.Should().Equal(errors);
    }

    [Fact]
    public void The_completion_threshold_validates_both_fields()
    {
        CompletionRule.Create(100, 0).IsSuccess.Should().BeTrue();
        CompletionRule.Create(null, null).Value.Should().Be(CompletionRule.None);
        CompletionRule.Create(0, -1).Failure!.Errors.Select(e => (e.Field, e.Code))
            .Should().Equal(("completionPercent", "out_of_range"), ("completionMinSec", "out_of_range"));
        CompletionRule.Create(101, null).Failure!.Errors.Should().ContainSingle(e => e.Message == "Wartość musi być od 1 do 100.");
    }

    [Fact]
    public void A_body_is_made_only_from_a_valid_processing_result()
    {
        var invalid = () => Body.From(MarkupProcessor.Process(":::nieznany\n:::"));
        invalid.Should().Throw<ArgumentException>();

        var body = Body.From(Processed("Akapit."));
        body.Copy().Should().Be(body);
    }
}
