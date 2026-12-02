using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library.MyCourses.GetMyCourses;
using Materials.Application.Features.Library;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Features.Reading;
using MediatR;
using GetMyCoursesQuery = Materials.Application.Features.Library.MyCourses.GetMyCourses.GetMyCourses;

namespace Materials.Infrastructure.Features.Library.MyCourses.GetMyCourses;

internal sealed class GetMyCoursesHandler(ICurrentUser user, ReaderDictionary dictionary, MyCourseComposer composer)
    : IRequestHandler<GetMyCoursesQuery, Result<MyCourseList>>
{
    public async Task<Result<MyCourseList>> Handle(GetMyCoursesQuery query, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var noUser)) return noUser;
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        return new MyCourseList(await composer.ComposeAsync(reader, userId.Value, null, cancellationToken));
    }
}
