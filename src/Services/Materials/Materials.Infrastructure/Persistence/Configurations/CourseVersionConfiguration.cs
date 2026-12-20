using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Configurations;

internal sealed class CourseVersionConfiguration : IEntityTypeConfiguration<CourseVersion>
{
    public const string PublishedIndex = "UQ_cuvex_courx_id_cuvex_language_published";

    public const string VersionNoIndex = "UQ_cuvex_courx_id_cuvex_language_cuvex_version_no";

    public void Configure(EntityTypeBuilder<CourseVersion> builder)
    {
        builder.ToTable("cuvex_course_version");
        builder.HasKey(x => x.Id).HasName("PK_cuvex_course_version");
        EditorialVersionColumns.Map<CourseVersion, CourseVersionId>(builder, "cuvex");
        EditorialVersionColumns.MapWorkflowLog<CourseVersion, CourseVersionId>(builder, "culog_course_version_workflow_log", "culog", "cuvex_id");

        builder.Property(x => x.CourseId).HasColumnName("courx_id");

        builder.HasMany(x => x.Experiences).WithOne().HasForeignKey(VersionChildren.VersionId).HasConstraintName("FK_cuexp_cuvex_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.Tags).WithOne().HasForeignKey(VersionChildren.VersionId).HasConstraintName("FK_cutag_cuvex_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.Modules).WithOne().HasForeignKey(VersionChildren.VersionId).HasConstraintName("FK_cumod_cuvex_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.References).WithOne().HasForeignKey(VersionChildren.VersionId).HasConstraintName("FK_curef_cuvex_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(x => x.Media).WithOne().HasForeignKey(VersionChildren.VersionId).HasConstraintName("FK_cumed_cuvex_id").OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Course>().WithMany().HasForeignKey(x => x.CourseId).HasConstraintName("FK_cuvex_courx_id").OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.CourseId).HasDatabaseName("IX_cuvex_courx_id")
            .IncludeProperties(x => new { x.Language, x.State, x.VersionNo, x.Title, x.ReviewDueAt, x.SourceVersionId });
        builder.HasIndex(x => new { x.State, x.CourseId }).HasDatabaseName("IX_cuvex_cuvex_state_courx_id");
        builder.HasIndex(x => new { x.CourseId, x.Language, x.VersionNo }).IsUnique().HasDatabaseName(VersionNoIndex);
        builder.HasIndex(x => new { x.CourseId, x.Language }).IsUnique().HasDatabaseName(PublishedIndex).HasFilter("[cuvex_state] = 'published'");
    }
}
