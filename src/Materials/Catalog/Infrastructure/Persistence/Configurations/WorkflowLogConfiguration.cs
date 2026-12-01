using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Catalog.Infrastructure.Persistence.ReadModel;

namespace Materials.Catalog.Infrastructure.Persistence.Configurations;

public sealed class WorkflowLogConfiguration : IEntityTypeConfiguration<Entities.WorkflowLog>
{
    public void Configure(EntityTypeBuilder<Entities.WorkflowLog> builder)
    {
        builder.ToTable("wflog_workflow_log", "catalog", t =>
        {
            t.HasCheckConstraint("CK_wflog_wflog_subject_kind", "[wflog_subject_kind] IN ('content', 'course')");
            t.HasCheckConstraint("CK_wflog_wflog_from_state", "[wflog_from_state] IN ('draft', 'in_review', 'approved', 'published', 'withdrawn')");
            t.HasCheckConstraint("CK_wflog_wflog_to_state", "[wflog_to_state] IN ('draft', 'in_review', 'approved', 'published', 'withdrawn')");
        });

        builder.HasKey(x => x.Id).HasName("PK_wflog_workflow_log");

        builder.Property(x => x.Id).HasColumnName("wflog_id");
        builder.Property(x => x.VersionId).HasColumnName("wflog_version_id");
        builder.Property(x => x.SubjectKind).HasColumnName("wflog_subject_kind").HasMaxLength(16).HasConversion<LowercaseEnumConverter<SubjectKind>>();
        builder.Property(x => x.FromState).HasColumnName("wflog_from_state").HasMaxLength(16).HasConversion<LowercaseEnumConverter<VersionState>>();
        builder.Property(x => x.ToState).HasColumnName("wflog_to_state").HasMaxLength(16).HasConversion<LowercaseEnumConverter<VersionState>>();
        builder.Property(x => x.UserId).HasColumnName("wflog_user_id").HasMaxLength(64);
        builder.Property(x => x.At).HasColumnName("wflog_at");
        builder.Property(x => x.Comment).HasColumnName("wflog_comment");

        builder.HasIndex(x => new { x.VersionId, x.SubjectKind }).HasDatabaseName("IX_wflog_wflog_version_id_wflog_subject_kind");
    }
}
