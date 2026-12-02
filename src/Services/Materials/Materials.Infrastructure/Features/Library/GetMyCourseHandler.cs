using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Library;
using Materials.Application.Features.Library.MyCourses;
using Materials.Application.Features.Library.MyCourses.GetMyCourse;
using Materials.Domain.BuildingBlocks;
using Materials.Infrastructure.Features.Reading;
using MediatR;

namespace Materials.Infrastructure.Features.Library;

/// <summary>Kurs użytkownika żądania z postępem; brak zapisu albo kurs niewidoczny to 404.</summary>
internal sealed class GetMyCourseHandler(ICurrentUser user, ReaderDictionary dictionary, MyCourseComposer composer)
    : IRequestHandler<GetMyCourse, Result<MyCourseDto>>
{
    public async Task<Result<MyCourseDto>> Handle(GetMyCourse query, CancellationToken cancellationToken)
    {
        if (!user.RequireUserId().TryGetValue(out var userId, out var noUser)) return noUser;
        if (!(await dictionary.CheckAsync(query.Experience, query.Language, cancellationToken)).TryGetValue(out var reader, out var invalidReader)) return invalidReader;
        return await composer.ComposeAsync(reader, userId.Value, query.CourseId, cancellationToken) is [var course]
            ? course
            : Failure.NotFound($"Kurs '{query.CourseId}' nie istnieje.");
    }
}
