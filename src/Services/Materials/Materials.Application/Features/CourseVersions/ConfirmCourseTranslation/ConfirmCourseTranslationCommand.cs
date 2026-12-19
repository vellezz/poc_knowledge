using Materials.Application.BuildingBlocks.Pipeline;

namespace Materials.Application.Features.CourseVersions.ConfirmCourseTranslation;

public sealed record ConfirmCourseTranslationCommand(Guid VersionId) : ICommand;
