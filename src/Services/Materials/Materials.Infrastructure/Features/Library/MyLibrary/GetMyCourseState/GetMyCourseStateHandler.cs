using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library;
using Materials.Application.Features.Library.MyLibrary;
using Materials.Application.Features.Library.MyLibrary.GetMyCourseState;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Features.Reading;
using MediatR;

namespace Materials.Infrastructure.Features.Library.MyLibrary.GetMyCourseState;

internal sealed class GetMyCourseStateHandler(ICurrentUser user, ReaderDictionary dictionary, ActivityReader activity, CourseSummaryReader courses)
    : IRequestHandler<GetMyCourseStateQuery, Result<CourseStateDto>>
{
    public async Task<Result<CourseStateDto>> Handle(GetMyCourseStateQuery query, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var noUser)) return noUser;
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        var visible = await courses.ByIdsAsync([query.CourseId], reader, cancellationToken);
        if (!visible.ContainsKey(query.CourseId)) return Failure.NotFound($"Kurs '{query.CourseId}' nie istnieje.");
        return await activity.CourseStateAsync(userId, query.CourseId, cancellationToken);
    }
}
