using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.CourseVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Catalog.Infrastructure.Persistence.WriteModel;

internal sealed class LessonWriteConfiguration : IEntityTypeConfiguration<Lesson>
{
    public void Configure(EntityTypeBuilder<Lesson> builder)
    {
        builder.ToTable("lesso_lesson", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_lesso_lesson");

        builder.Property(x => x.Id).HasColumnName("lesso_id").HasConversion(IdConversions.LessonId).ValueGeneratedNever();
        builder.Property<CourseModuleId>(CourseModuleWriteConfiguration.ModuleId).HasColumnName("cumod_id").HasConversion(IdConversions.CourseModuleId);
        builder.Property(x => x.Order).HasColumnName("lesso_order");
        builder.Property(x => x.ContentId).HasColumnName("contx_id").HasConversion(IdConversions.ContentId);
    }
}
