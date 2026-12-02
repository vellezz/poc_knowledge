using Materials.Domain.Library.Enrollments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

internal sealed class EnrollmentConfiguration : IEntityTypeConfiguration<Enrollment>
{
    public void Configure(EntityTypeBuilder<Enrollment> builder)
    {
        builder.ToTable("enrol_enrollment", "materials");

        builder.HasKey(x => x.Id).HasName("PK_enrol_enrollment");

        builder.Property(x => x.Id).HasColumnName("enrol_id").HasConversion(IdConversions.EnrollmentId).ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("enrol_user_id").HasMaxLength(64).HasConversion(IdConversions.UserId);
        builder.Property(x => x.CourseId).HasColumnName("enrol_course_id");
        builder.Property(x => x.CourseVersionId).HasColumnName("enrol_course_version_id");
        builder.Property(x => x.LastLessonId).HasColumnName("enrol_last_lesson_id");
        builder.Property(x => x.EnrolledAt).HasColumnName("enrol_enrolled_at");
        builder.Property(x => x.MovedAt).HasColumnName("enrol_moved_at");
        builder.Property(x => x.CompletedAt).HasColumnName("enrol_completed_at");
        builder.Property<byte[]>("RowVersion").HasColumnName("enrol_row_version").IsRowVersion().IsRequired();

        builder.HasIndex(x => new { x.UserId, x.CourseId }).IsUnique().HasDatabaseName("UQ_enrol_enrol_user_id_enrol_course_id");

        builder.Ignore(x => x.DomainEvents);
    }
}
