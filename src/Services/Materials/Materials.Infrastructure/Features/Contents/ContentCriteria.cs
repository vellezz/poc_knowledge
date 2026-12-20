using Materials.Application.Common;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Contents;

/// <summary>What narrows the materials, the same for the list and for the numbers above it.</summary>
internal sealed record ContentCriteria(LanguageCode? Language, ContentType? Type, ExperienceCode? Experience, DictionaryCode? Tag, bool Stale, bool ReviewOverdue, string? Q)
{
    /// <summary>Only the materials this editor has worked on: started a version or moved it through the workflow.</summary>
    public string? Editor { get; init; }

    /// <summary>The bin: the deleted materials instead of the living ones.</summary>
    public bool Deleted { get; init; }

    public static Result<ContentCriteria> Create(string? language, string? type, string? experience, string? tag, bool? stale, bool? reviewOverdue, string? q)
    {
        if (!QueryParameter.Optional(language, "language", LanguageCode.Create).TryGetValue(out var parsedLanguage, out var invalidLanguage)) return invalidLanguage;
        if (!QueryParameter.OptionalEnum<ContentType>(type, "type").TryGetValue(out var parsedType, out var invalidType)) return invalidType;
        if (!QueryParameter.Optional(experience, "experience", ExperienceCode.Create).TryGetValue(out var parsedExperience, out var invalidExperience)) return invalidExperience;
        if (!QueryParameter.Optional(tag, "tag", DictionaryCode.Create).TryGetValue(out var parsedTag, out var invalidTag)) return invalidTag;
        if (!QueryParameter.OptionalText(q, "q").TryGetValue(out var text, out var invalidQ)) return invalidQ;
        return new ContentCriteria(parsedLanguage, parsedType, parsedExperience, parsedTag, stale is true, reviewOverdue is true, text);
    }

    public IQueryable<Content> Matching(MaterialsDbContext db, TimeProvider clock, VersionState? state, bool? todo)
    {
        var (language, type, experience, tag, q) = (Language, Type, Experience, Tag, Q);
        var contents = Deleted ? db.Contents.IgnoreQueryFilters().Where(c => c.IsDeleted).AsNoTracking() : db.Contents.AsNoTracking();
        if (type is not null) contents = contents.Where(c => c.Type == type);
        // One version has to meet all the conditions, so a published material of another experience is not found.
        if (state is not null || language is not null || experience is not null || tag is not null || Stale || ReviewOverdue)
        {
            var matching = db.ContentVersions.Where(v => (state == null || v.State == state) && (language == null || v.Language == language)
                && (experience == null || v.Experiences.Any(e => e.Code == experience))
                && (tag == null || v.Tags.Any(t => t.Code == tag)));
            if (Stale) matching = matching.WhereStale(db);
            if (ReviewOverdue) matching = matching.WhereReviewOverdue(clock);
            contents = contents.Where(c => matching.Any(v => v.ContentId == c.Id));
        }

        if (Editor is { } editor) contents = contents.Where(c => db.ContentVersions.Any(v => v.ContentId == c.Id && v.WorkflowLog.Any(entry => entry.UserId == editor)));

        if (todo is { } waits)
        {
            var waiting = db.ContentVersions.WhereWaiting(db, clock);
            // A material without any version still waits for its first text.
            contents = contents.Where(c => (waiting.Any(v => v.ContentId == c.Id) || !db.ContentVersions.Any(v => v.ContentId == c.Id)) == waits);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            contents = contents.Where(c => db.ContentVersions.Any(v => v.ContentId == c.Id
                && (EF.Functions.Collate(v.Title, SearchCollation.Name).Contains(q)
                    || EF.Functions.Collate(v.Summary!, SearchCollation.Name).Contains(q)
                    || EF.Functions.Collate(v.Body.Markdown, SearchCollation.Name).Contains(q)
                    || db.Tags.Any(t => t.Language == v.Language && v.Tags.Any(own => own.Code == t.Code) && EF.Functions.Collate(t.Name, SearchCollation.Name).Contains(q)))));
        }

        return contents;
    }
}
