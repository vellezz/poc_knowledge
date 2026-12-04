using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features;
using Materials.Application.Features.Library;
using Materials.Application.Features.Library.MyCourses;
using Materials.Application.Features.Library.MyCourses.GetMyCourses;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Features.Reading;
using MediatR;

namespace Materials.Infrastructure.Features.Library.MyCourses.GetMyCourses;

internal sealed class GetMyCoursesHandler(ICurrentUser user, ReaderDictionary dictionary, MyCourseComposer composer)
    : IRequestHandler<GetMyCoursesQuery, Result<ItemList<MyCourseDto>>>
{
    public async Task<Result<ItemList<MyCourseDto>>> Handle(GetMyCoursesQuery query, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var noUser)) return noUser;
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        return new ItemList<MyCourseDto>(await composer.ComposeAsync(reader, userId, null, cancellationToken));
    }
}
