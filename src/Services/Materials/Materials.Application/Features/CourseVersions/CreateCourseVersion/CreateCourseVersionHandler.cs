using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;

namespace Materials.Application.Features.CourseVersions.CreateCourseVersion;

/// <summary>
/// Wczytuje żywy kurs, język ze słownika, wersję źródłową i stan linii i woła <see cref="Course.StartVersion"/>; nowy
/// agregat trafia do repozytorium.
/// </summary>
internal sealed class CreateCourseVersionHandler(
    ICourseRepository courses, ICourseVersionRepository versions, IReferenceDirectory directory, ICurrentUser user, IClock clock)
    : ICommandHandler<CreateCourseVersion, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCourseVersion command, CancellationToken cancellationToken)
    {
        var course = await courses.GetAsync(CourseId.From(command.CourseId), cancellationToken);
        if (course is null) return CourseErrors.NotFound(command.CourseId);
        var language = string.IsNullOrWhiteSpace(command.Language) ? null : await directory.FindLanguageAsync(command.Language, cancellationToken);
        if (language is not { } languageCode) return CourseVersionErrors.UnknownLanguage(command.Language);
        var source = command.FromVersionId is { } sourceId ? await versions.GetAsync(CourseVersionId.From(sourceId), cancellationToken) : null;
        if (command.FromVersionId is { } requestedSource && source is null) return CourseVersionErrors.UnknownSourceVersion(requestedSource);
        var line = await versions.GetLineAsync(course.Id, languageCode, cancellationToken);
        if (!course.StartVersion(languageCode, line, source, user.AsEditor(), clock.UtcNow).TryGetValue(out var version, out var failure)) return failure;
        versions.Add(version);
        return version.Id.Value;
    }
}
