using Materials.Catalog.Application.Common;
using Materials.Catalog.Application.Features.Versions;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.ContentVersions;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.Workflow;
using Materials.Shared.Application;
using Materials.Shared.Domain;
using MediatR;
using EnumText = Materials.Catalog.Domain.Common.EnumText;

namespace Materials.Catalog.Application.Features.Workflow;

/// <summary>Obieg wersji materiału: blokady publikacji z <see cref="ContentPublicationGuards"/> i zdarzenia publikacji/wycofania.</summary>
internal sealed class TransitionVersionHandler(
    IContentRepository contents, IContentVersionRepository versions, IReferenceDirectory directory,
    ICatalogUnitOfWork unitOfWork, IPersistenceErrors persistence, TimeProvider clock)
    : EditorialTransitionHandler<ContentVersion, ContentVersionId, Content, ContentId>(contents, versions, unitOfWork, persistence, clock),
      IRequestHandler<TransitionVersion, Result<TransitionResult>>
{
    public Task<Result<TransitionResult>> Handle(TransitionVersion request, CancellationToken ct)
        => TransitionAsync(ContentVersionId.From(request.VersionId), request.To, request.Comment, new EditorialActor(request.UserId, request.Role), ct);

    protected override ContentId ParentOf(ContentVersion version) => version.ContentId;

    /// <summary>
    /// Blokady samej wersji, a na końcu ponowne sprawdzenie istnienia wszystkich kodów (słowniki mogły się zmienić od zapisu)
    /// tymi samymi sprawdzeniami co przy zapisie.
    /// </summary>
    protected override async Task<Failure?> CheckPublicationAsync(ContentVersion version, CancellationToken ct)
    {
        var checkedVersion = ContentPublicationGuards.CheckVersion(version);
        if (!checkedVersion.IsSuccess)
        {
            return checkedVersion.Failure;
        }

        var errors = new List<ValidationError>();
        await new ReferenceChecks(directory).CheckAsync(version.Language, StoredCommand(version), checkedVersion.Value, ContentRevision.CopyOf(version), errors, ct);
        return ContentPublicationGuards.CheckReferences(errors).Failure;
    }

    protected override void Apply(
        ContentVersion version, WorkflowStep step, Content parent, IReadOnlyCollection<ContentVersionId> superseded, DateTimeOffset now)
        => version.ApplyTransition(step, parent, superseded, now);

    /// <summary>Zapisana wersja w kształcie komendy zapisu — wejście dla tych samych sprawdzeń co przy zapisie.</summary>
    private static SaveVersionCommand StoredCommand(ContentVersion v) => new(
        v.Title, v.Summary, v.DurationSec, v.Level, v.AgeBand, v.ReviewDueAt, v.IsMajorChange,
        v.Completion.Percent, v.Completion.MinSec, v.MinAppVersion, v.AllowOffline, v.OfflineSizeBytes,
        v.Body.Markdown,
        [.. v.Experiences.Select(e => e.Code)],
        [.. v.Tags.Select(t => t.Code)],
        [.. v.People.Select(p => new PersonRef(p.Code, EnumText.ToText(p.Role)))],
        [.. v.Sources.Select(s => new SourceItem(s.Code, s.Text, s.Url, s.Doi))],
        []);
}
