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
    : IRequestHandler<CreateCourseVersionCommand, Result<WrittenVersion>>
{
    public async Task<Result<WrittenVersion>> Handle(CreateCourseVersionCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireEditor().TryGetValue(out var editor, out var noEditor)) return noEditor;
        var course = await courses.GetAsync(CourseId.From(command.CourseId), cancellationToken);
        if (course is null) return CourseErrors.NotFound(command.CourseId);
        if (!LanguageCode.Create(command.Language, "language").TryGetValue(out var languageCode, out var invalidLanguage)) return invalidLanguage;
        if (!await directory.LanguageExistsAsync(languageCode, cancellationToken)) return LanguageErrors.Unknown(languageCode);
        CourseVersion? source = null;
        if (command.FromVersionId is { } sourceId)
        {
            source = await versions.GetAsync(CourseVersionId.From(sourceId), cancellationToken);
            if (source is null) return CourseVersionErrors.UnknownSourceVersion(sourceId);
        }

        var line = await versions.GetLineAsync(course.Id, languageCode, cancellationToken);
        if (!course.StartVersion(languageCode, line, source, editor, clock.GetUtcNow()).TryGetValue(out var version, out var failure)) return failure;
        versions.Add(version);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return WrittenVersion.From(version);
    }
}
