using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class CourseVersionTagRowConfiguration : IEntityTypeConfiguration<CourseVersionTagRow>
{
    public void Configure(EntityTypeBuilder<CourseVersionTagRow> builder)
    {
        builder.ToTable("cutag_course_version_tag", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("cutag_id");
        builder.Property(x => x.VersionId).HasColumnName("cuvex_id");
        builder.Property(x => x.TagCode).HasColumnName("cutag_tag_code").HasMaxLength(64);

        builder.HasOne(x => x.CourseVersion).WithMany(x => x.Tags).HasForeignKey(x => x.VersionId);
    }
}
