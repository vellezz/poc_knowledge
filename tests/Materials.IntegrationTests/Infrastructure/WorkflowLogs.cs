using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;
using Materials.Domain.CourseVersions;
using Materials.Domain.Workflow;
using Materials.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Materials.IntegrationTests.Infrastructure;

internal static class WorkflowLogs
{
    public static Task<List<WorkflowLogEntry>> OfContentVersionAsync(this MaterialsAppFixture fixture, Guid versionId)
        => fixture.WithTestDbAsync(db => ReadAsync<ContentVersion, ContentVersionId>(db.ContentVersions.Where(v => v.Id == ContentVersionId.From(versionId))));

    public static Task<List<WorkflowLogEntry>> OfCourseVersionAsync(this MaterialsAppFixture fixture, Guid versionId)
        => fixture.WithTestDbAsync(db => ReadAsync<CourseVersion, CourseVersionId>(db.CourseVersions.Where(v => v.Id == CourseVersionId.From(versionId))));

    public static Task<int> AppendContentEntryAsync(MaterialsDbContext db, Guid id, Guid versionId, DateTimeOffset at, string comment)
        => db.Database.ExecuteSqlAsync($"""
            INSERT INTO [materials].[cvlog_content_version_workflow_log] ([cvlog_id], [covex_id], [cvlog_from_state], [cvlog_to_state], [cvlog_user_id], [cvlog_at], [cvlog_comment])
            VALUES ({id}, {versionId}, 'draft', 'in_review', 'u', {at.UtcDateTime}, {comment})
            """, TestContext.Current.CancellationToken);

    public static Task<int> AppendCourseEntryAsync(MaterialsDbContext db, Guid id, Guid versionId, DateTimeOffset at, string comment)
        => db.Database.ExecuteSqlAsync($"""
            INSERT INTO [materials].[culog_course_version_workflow_log] ([culog_id], [cuvex_id], [culog_from_state], [culog_to_state], [culog_user_id], [culog_at], [culog_comment])
            VALUES ({id}, {versionId}, 'draft', 'in_review', 'u', {at.UtcDateTime}, {comment})
            """, TestContext.Current.CancellationToken);

    private static Task<List<WorkflowLogEntry>> ReadAsync<TVersion, TId>(IQueryable<TVersion> version)
        where TVersion : EditorialVersion<TId>
        where TId : struct, IEquatable<TId>, IStronglyTypedId<TId>
        => version.IgnoreQueryFilters().AsNoTracking().SelectMany(v => v.WorkflowLog)
            .OrderBy(l => l.At).ThenBy(l => EF.Property<Guid>(l, "Id")).ToListAsync(TestContext.Current.CancellationToken);
}
