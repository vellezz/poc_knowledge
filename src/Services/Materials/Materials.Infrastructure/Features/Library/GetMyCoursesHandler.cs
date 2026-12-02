using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library;
using Materials.Application.Features.Library.MyCourses.GetMyCourses;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Features.Reading;
using MediatR;

namespace Materials.Infrastructure.Features.Library;

/// <summary>Kursy użytkownika żądania z postępem, od najnowszego zapisu; tylko kursy widoczne teraz.</summary>
internal sealed class GetMyCoursesHandler(ICurrentUser user, ReaderDictionary dictionary, MyCourseComposer composer)
    : IRequestHandler<GetMyCourses, Result<MyCourseList>>
{
    public async Task<Result<MyCourseList>> Handle(GetMyCourses query, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var noUser)) return noUser;
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        return new MyCourseList(await composer.ComposeAsync(reader, userId.Value, null, cancellationToken));
    }
}
