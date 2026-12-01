using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.CourseVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Catalog.Infrastructure.Persistence.WriteModel;

internal sealed class CourseModuleWriteConfiguration : IEntityTypeConfiguration<CourseModule>
{
    public const string ModuleId = "CourseModuleId";

    public void Configure(EntityTypeBuilder<CourseModule> builder)
    {
        builder.ToTable("cumod_course_module", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_cumod_course_module");

        builder.Property(x => x.Id).HasColumnName("cumod_id").HasConversion(IdConversions.CourseModuleId).ValueGeneratedNever();
        CourseVersionChildren.MapVersionId(builder);
        builder.Property(x => x.Order).HasColumnName("cumod_order");
        builder.Property(x => x.Title).HasColumnName("cumod_title").HasMaxLength(300);

        builder.HasMany(x => x.Lessons).WithOne().HasForeignKey(ModuleId).HasConstraintName("FK_lesso_cumod_id").OnDelete(DeleteBehavior.Cascade);
    }
}
