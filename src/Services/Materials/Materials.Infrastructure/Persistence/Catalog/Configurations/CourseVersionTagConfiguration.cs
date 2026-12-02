using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Infrastructure.Persistence.Catalog.ReadModel;

namespace Materials.Infrastructure.Persistence.Catalog.Configurations;

public sealed class CourseVersionTagConfiguration : IEntityTypeConfiguration<Entities.CourseVersionTag>
{
    public void Configure(EntityTypeBuilder<Entities.CourseVersionTag> builder)
    {
        builder.ToTable("cutag_course_version_tag", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_cutag_course_version_tag");

        builder.Property(x => x.Id).HasColumnName("cutag_id");
        builder.Property(x => x.VersionId).HasColumnName("cuvex_id");
        builder.Property(x => x.TagCode).HasColumnName("cutag_tag_code").HasMaxLength(64);

        builder.HasOne(x => x.CourseVersion).WithMany(x => x.Tags).HasForeignKey(x => x.VersionId).HasConstraintName("FK_cutag_cuvex_id").OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.VersionId, x.TagCode }).IsUnique().HasDatabaseName("UQ_cutag_cuvex_id_cutag_tag_code");
    }
}
