using Materials.Infrastructure.Search.Editorial;
using Materials.Application.Features;
using Materials.Domain.ContentVersions;
using Materials.Domain.CourseVersions;
using Materials.Application.Common;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Courses;
using Materials.Infrastructure.Features.Common;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Features.Courses;

/// <summary>What narrows the courses, the same for the list and for the numbers above it.</summary>
internal sealed record CourseCriteria(LanguageCode? Language, ExperienceCode? Experience, string? Q)
{
    /// <summary>Only the courses this editor has worked on: started a version or moved it through the workflow.</summary>
    public string? Editor { get; init; }

    /// <summary>How the configured engine looks for <see cref="Q"/>; without it the database reads every title.</summary>
    public TextMatch? Text { get; init; }

    /// <summary>The bin: only the deleted courses, with the versions they had.</summary>
    public bool Deleted { get; init; }

    public static Result<CourseCriteria> Create(string? language, string? experience, string? q)
    {
        if (!QueryParameter.Optional(language, "language", LanguageCode.Create).TryGetValue(out var parsedLanguage, out var invalidLanguage)) return invalidLanguage;
        if (!QueryParameter.Optional(experience, "experience", ExperienceCode.Create).TryGetValue(out var parsedExperience, out var invalidExperience)) return invalidExperience;
        if (!QueryParameter.OptionalText(q, "q").TryGetValue(out var text, out var invalidQ)) return invalidQ;
        return new CourseCriteria(parsedLanguage, parsedExperience, text);
    }

    public IQueryable<Course> Matching(MaterialsDbContext db, TimeProvider clock, VersionState? state, bool? todo)
    {
        var (language, experience, q) = (Language, Experience, Q);
        var courses = Deleted ? db.Courses.IgnoreQueryFilters().Where(c => c.IsDeleted).AsNoTracking() : db.Courses.AsNoTracking();
        if (state is not null || language is not null || experience is not null)
        {
            courses = courses.Where(c => db.CourseVersions.Any(v => v.CourseId == c.Id
                && (state == null || v.State == state) && (language == null || v.Language == language)
                && (experience == null || v.Experiences.Any(e => e.Code == experience))));
        }

        if (Editor is { } editor) courses = courses.Where(c => db.CourseVersions.Any(v => v.CourseId == c.Id && v.WorkflowLog.Any(entry => entry.UserId == editor)));

        if (todo is { } waits)
        {
            var waiting = db.CourseVersions.WhereWaiting(db, clock);
            // A course without any version still waits for its first text.
            courses = courses.Where(c => (waiting.Any(v => v.CourseId == c.Id) || !db.CourseVersions.Any(v => v.CourseId == c.Id)) == waits);
        }

        var text = Text ?? (string.IsNullOrWhiteSpace(q) ? null : TextMatch.Scanning(q));
        if (text?.VersionIds is { } found)
        {
            var ids = found.Select(CourseVersionId.From).ToList();
            courses = courses.Where(c => db.CourseVersions.Any(v => v.CourseId == c.Id && ids.Contains(v.Id)));
        }

        if (text?.FullText is { } term)
        {
            courses = courses.Where(c => db.CourseVersions.Any(v => v.CourseId == c.Id
                && (EF.Functions.Contains(v.Title, term) || EF.Functions.Contains(v.Summary!, term) || EF.Functions.Contains(v.Body.Markdown, term))));
        }

        if (text?.Scan is { } scanned)
        {
            q = scanned;
            courses = courses.Where(c => db.CourseVersions.Any(v => v.CourseId == c.Id && EF.Functions.Collate(v.Title, SearchCollation.Name).Contains(q)));
        }

        return courses;
    }
}
