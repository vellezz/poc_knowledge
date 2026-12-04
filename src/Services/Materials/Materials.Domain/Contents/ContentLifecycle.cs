using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;
using Materials.Domain.Markup;
using Materials.Domain.Workflow;

namespace Materials.Domain.Contents;

// A content and its versions are separate aggregates saved in one transaction. A step that touches more than one of them
// is coordinated here, so each aggregate changes only itself and raises only its own events.
public static class ContentLifecycle
{
    public static Result Revise(
        Content content, ContentVersion version, EditorialActor actor, ContentRevision revision, MarkupResult body,
        IReadOnlyList<ValidationError> unknownCodes, DateTimeOffset now)
    {
        if (version.Revise(actor, revision, body, unknownCodes).TryGetFailure(out var failure)) return failure;
        content.RecordDraftChange(now);
        return Result.Success();
    }

    public static Result Publish(
        Content content, ContentVersion version, ContentVersion? currentPublication, EditorialActor actor, string? comment, MarkupResult body,
        IReadOnlyList<ValidationError> brokenReferences, DateTimeOffset now)
    {
        if (version.Publish(content, actor, comment, body, brokenReferences, now).TryGetFailure(out var failure)) return failure;
        currentPublication?.WithdrawAsSuperseded(actor, now);
        content.RecordPublication(now);
        return Result.Success();
    }

    public static Result Delete(
        Content content, ContentUsage usage, IReadOnlyList<ContentVersion> publishedVersions, EditorialActor actor, DateTimeOffset now)
    {
        if (content.Delete(actor, usage, now).TryGetFailure(out var failure)) return failure;
        foreach (var version in publishedVersions.OrderBy(v => v.Language.Value, StringComparer.Ordinal))
        {
            version.WithdrawWithDeletedSubject(content.Slug, actor, now);
        }

        return Result.Success();
    }
}
