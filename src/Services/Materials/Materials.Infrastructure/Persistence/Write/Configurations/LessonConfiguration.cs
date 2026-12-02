using Materials.Domain.Contents;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

internal sealed class LessonConfiguration : IEntityTypeConfiguration<Lesson>
{
    public void Configure(EntityTypeBuilder<Lesson> builder)
    {
        builder.ToTable("lesso_lesson", "materials");

        builder.HasKey(x => x.Id).HasName("PK_lesso_lesson");

        builder.Property(x => x.Id).HasColumnName("lesso_id").HasConversion(IdConversions.LessonId).ValueGeneratedNever();
        builder.Property<CourseModuleId>(CourseModuleConfiguration.ModuleId).HasColumnName("cumod_id").HasConversion(IdConversions.CourseModuleId);
        builder.Property(x => x.Order).HasColumnName("lesso_order");
        builder.Property(x => x.ContentId).HasColumnName("contx_id").HasConversion(IdConversions.ContentId);

        // Materiał lekcji to inny agregat: tylko klucz obcy schematu, bez nawigacji.
        builder.HasOne<Content>().WithMany().HasForeignKey(x => x.ContentId).HasConstraintName("FK_lesso_contx_id").OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(CourseModuleConfiguration.ModuleId).HasDatabaseName("IX_lesso_cumod_id");
        builder.HasIndex(x => x.ContentId).HasDatabaseName("IX_lesso_contx_id");
    }
}
