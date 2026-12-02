using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read.Models;
using Materials.Infrastructure.Persistence.Conversion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class WorkflowLogRowConfiguration : IEntityTypeConfiguration<WorkflowLogRow>
{
    public void Configure(EntityTypeBuilder<WorkflowLogRow> builder)
    {
        builder.ToTable("wflog_workflow_log", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("wflog_id");
        builder.Property(x => x.VersionId).HasColumnName("wflog_version_id");
        builder.Property(x => x.SubjectKind).HasColumnName("wflog_subject_kind").HasMaxLength(16).HasConversion<LowercaseEnumConverter<SubjectKind>>();
        builder.Property(x => x.FromState).HasColumnName("wflog_from_state").HasMaxLength(16).HasConversion<LowercaseEnumConverter<VersionState>>();
        builder.Property(x => x.ToState).HasColumnName("wflog_to_state").HasMaxLength(16).HasConversion<LowercaseEnumConverter<VersionState>>();
        builder.Property(x => x.UserId).HasColumnName("wflog_user_id").HasMaxLength(64);
        builder.Property(x => x.At).HasColumnName("wflog_at");
        builder.Property(x => x.Comment).HasColumnName("wflog_comment");
    }
}
