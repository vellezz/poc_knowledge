using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Entities = Materials.Catalog.Infrastructure.Persistence.ReadModel;

namespace Materials.Catalog.Infrastructure.Persistence.Configurations;

public sealed class LessonConfiguration : IEntityTypeConfiguration<Entities.Lesson>
{
    public void Configure(EntityTypeBuilder<Entities.Lesson> builder)
    {
        builder.ToTable("lesso_lesson", "catalog");

        builder.HasKey(x => x.Id).HasName("PK_lesso_lesson");

        builder.Property(x => x.Id).HasColumnName("lesso_id");
        builder.Property(x => x.CourseModuleId).HasColumnName("cumod_id");
        builder.Property(x => x.Order).HasColumnName("lesso_order");
        builder.Property(x => x.ContentId).HasColumnName("contx_id");

        builder.HasOne(x => x.CourseModule).WithMany(x => x.Lessons).HasForeignKey(x => x.CourseModuleId).HasConstraintName("FK_lesso_cumod_id").OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Content).WithMany().HasForeignKey(x => x.ContentId).HasConstraintName("FK_lesso_contx_id").OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.CourseModuleId).HasDatabaseName("IX_lesso_cumod_id");
        builder.HasIndex(x => x.ContentId).HasDatabaseName("IX_lesso_contx_id");
    }
}
