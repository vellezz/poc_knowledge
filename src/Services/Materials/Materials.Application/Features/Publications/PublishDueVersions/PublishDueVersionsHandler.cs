using Materials.Application.BuildingBlocks;
using Materials.Application.Features.ContentVersions;
using Materials.Application.Features.CourseVersions;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Domain.CourseVersions;
using Materials.Domain.Workflow;
using MediatR;

namespace Materials.Application.Features.Publications.PublishDueVersions;

// A version is published in the name of the one who planned it. Every version is saved by itself,
// so one that cannot be published does not hold back the others.
internal sealed class PublishDueVersionsHandler(
    IContentVersionRepository contentVersions, ICourseVersionRepository courseVersions,
    ContentPublication contents, CoursePublication courses, TimeProvider clock, IUnitOfWork unitOfWork)
    : IRequestHandler<PublishDueVersionsCommand, Result<DuePublications>>
{
    public async Task<Result<DuePublications>> Handle(PublishDueVersionsCommand command, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var (published, givenUp) = (0, 0);
        foreach (var version in await contentVersions.ListDueForPublicationAsync(now, command.AtMost, cancellationToken))
        {
            var result = await contents.PublishAsync(version, Planner(version.PublishBy), WorkflowComments.Scheduled, now, cancellationToken);
            if (result.TryGetFailure(out var failure)) version.GiveUpPublication(failure, now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            if (failure is null) published++; else givenUp++;
        }
        foreach (var version in await courseVersions.ListDueForPublicationAsync(now, command.AtMost, cancellationToken))
        {
            var result = await courses.PublishAsync(version, Planner(version.PublishBy), WorkflowComments.Scheduled, now, cancellationToken);
            if (result.TryGetFailure(out var failure)) version.GiveUpPublication(failure, now);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            if (failure is null) published++; else givenUp++;
        }
        return new DuePublications(published, givenUp);
    }

    private static EditorialActor Planner(string? userId) => new(userId ?? string.Empty, [EditorialPermission.Publish]);
}
