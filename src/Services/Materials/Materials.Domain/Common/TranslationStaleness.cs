using Materials.Domain.Common;

namespace Materials.Domain.Common;

public static class TranslationStaleness
{
    public static bool IsStale(Guid? sourceVersionId, IReadOnlyCollection<VersionLineFact> versionsOfParent)
    {
        if (sourceVersionId is not { } sourceId || versionsOfParent.FirstOrDefault(v => v.Id == sourceId) is not { } source)
        {
            return false;
        }

        return versionsOfParent.Any(v =>
            v.Language == source.Language
            && v.VersionNo > source.VersionNo
            && v.IsMajorChange
            && v.State is VersionState.Published or VersionState.Withdrawn);
    }
}
