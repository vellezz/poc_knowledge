using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.Languages;
using MediatR;

namespace Materials.Application.Features.CourseVersions.CreateCourseVersion;

internal sealed class CreateCourseVersionHandler(
    ICourseRepository courses, ICourseVersionRepository versions, IReferenceDirectory directory, ICurrentUser user, TimeProvider clock, IUnitOfWork unitOfWork)
    : IRequestHandler<CreateCourseVersionCommand, Result<WrittenCourseVersion>>
{
    public async Task<Result<WrittenCourseVersion>> Handle(CreateCourseVersionCommand command, CancellationToken cancellationToken)
    {
        var course = await courses.GetAsync(CourseId.From(command.CourseId), cancellationToken);
        if (course is null) return CourseErrors.NotFound(command.CourseId);
        if (command.Language is not { } languageCode || !await directory.LanguageExistsAsync(languageCode, cancellationToken)) return LanguageErrors.Unknown(command.Language);
        var source = command.FromVersionId is { } sourceId ? await versions.GetAsync(CourseVersionId.From(sourceId), cancellationToken) : null;
        if (command.FromVersionId is { } requestedSource && source is null) return CourseVersionErrors.UnknownSourceVersion(requestedSource);
        var line = await versions.GetLineAsync(course.Id, languageCode, cancellationToken);
        if (!course.StartVersion(languageCode, line, source, user.AsEditor(), clock.GetUtcNow()).TryGetValue(out var version, out var failure)) return failure;
        versions.Add(version);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return WrittenCourseVersion.From(version);
    }
}
