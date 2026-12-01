using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Catalog.Infrastructure.Persistence.ReadModel;

namespace Materials.Catalog.Infrastructure.Persistence.Configurations;

public sealed class CourseModuleConfiguration : IEntityTypeConfiguration<Entities.CourseModule>
{
    public void Configure(EntityTypeBuilder<Entities.CourseModule> builder)
    {
        builder.ToTable("cumod_course_module", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_cumod_course_module");

        builder.Property(x => x.Id).HasColumnName("cumod_id");
        builder.Property(x => x.CourseVersionId).HasColumnName("cuvex_id");
        builder.Property(x => x.Order).HasColumnName("cumod_order");
        builder.Property(x => x.Title).HasColumnName("cumod_title").HasMaxLength(300);

        builder.HasOne(x => x.CourseVersion).WithMany(x => x.Modules).HasForeignKey(x => x.CourseVersionId).HasConstraintName("FK_cumod_cuvex_id").OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.CourseVersionId).HasDatabaseName("IX_cumod_cuvex_id");
    }
}
