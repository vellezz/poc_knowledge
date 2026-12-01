using Materials.Activity.Domain.CatalogView;
using Materials.Activity.Domain.ClientEvents;
using Materials.Activity.Domain.Common;
using Materials.Activity.Domain.Progress;

namespace Materials.Tests.Domain.Activity;

/// <summary>Wspólne dane testów domeny Aktywności.</summary>
internal static class ActivitySamples
{
    public static readonly DateTimeOffset T0 = new(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);

    public static readonly UserId User = UserId.From("user-1");

    public static readonly Guid ContentId = Guid.Parse("0198a000-0000-7000-8000-000000000001");

    public static VersionFacts Version(
        string language = "pl", int? percent = 90, int? minSec = 60, Guid[]? quizzes = null, string[]? experiences = null, Guid? versionId = null)
        => new(ContentId, versionId ?? Guid.CreateVersion7(), language, percent, minSec, quizzes ?? [], experiences ?? ["mental"]);

    public static ClientEventInput Input(
        string type, Guid? contentId = null, Guid? versionId = null, int? percent = null, int? position = null, int? delta = null,
        string? blockId = null, string? itemId = null, bool? done = null, int? rating = null,
        Guid? courseId = null, Guid? courseVersionId = null, Guid? lessonId = null)
        => new(Guid.NewGuid(), type, T0, contentId, versionId, percent, position, delta, blockId, itemId, done, rating, courseId, courseVersionId, lessonId);

    public static ProgressEntry Entry(VersionFacts version, DateTimeOffset at, int? percent = null, int? position = null, int? seconds = null)
    {
        ProgressPercent? p = null;
        Position? pos = null;
        TimeSpentDelta? d = null;
        if (percent is { } pv && ProgressPercent.TryCreate(pv, out var pp))
            p = pp;
        if (position is { } posv && Position.TryCreate(posv, out var pq))
            pos = pq;
        if (seconds is { } sv && TimeSpentDelta.TryCreate(sv, out var dd))
            d = dd;
        return new ProgressEntry(version, at, p, pos, d);
    }
}
