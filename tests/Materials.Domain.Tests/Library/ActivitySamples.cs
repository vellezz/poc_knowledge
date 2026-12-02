using Materials.Domain.Library.CatalogView;
using Materials.Domain.Library.Common;

namespace Materials.Domain.Tests.Library;

/// <summary>Wspólne dane testów domeny Aktywności.</summary>
internal static class ActivitySamples
{
    public static readonly DateTimeOffset T0 = new(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);

    public static readonly UserId User = UserId.From("user-1");

    public static readonly Guid ContentId = Guid.Parse("0198a000-0000-7000-8000-000000000001");

    public static VersionFacts Version(
        string language = "pl", int? percent = 90, int? minSec = 60, Guid[]? quizzes = null, string[]? experiences = null, Guid? versionId = null)
        => new(ContentId, versionId ?? Guid.CreateVersion7(), Lang(language), percent, minSec, quizzes ?? [], [.. (experiences ?? ["mental"]).Select(Exp)]);

    public static CourseFacts Course(params Guid[] lessonContents)
        => new(Guid.NewGuid(), Guid.NewGuid(), Lang("pl"), [.. lessonContents.Select(c => new LessonFact(Guid.NewGuid(), c))], [Exp("mental")]);
}
