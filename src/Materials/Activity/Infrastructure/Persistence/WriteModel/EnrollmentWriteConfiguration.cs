using Materials.Activity.Domain.Enrollments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Activity.Infrastructure.Persistence.WriteModel;

internal sealed class EnrollmentWriteConfiguration : IEntityTypeConfiguration<Enrollment>
{
    public void Configure(EntityTypeBuilder<Enrollment> builder)
    {
        builder.ToTable("enrol_enrollment", "activity");

        builder.HasKey(x => x.Id).HasName("PK_enrol_enrollment");

        builder.Property(x => x.Id).HasColumnName("enrol_id").HasConversion(IdConversions.EnrollmentId).ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("enrol_user_id").HasMaxLength(64).HasConversion(IdConversions.UserId);
        builder.Property(x => x.CourseId).HasColumnName("enrol_course_id");
        builder.Property(x => x.CourseVersionId).HasColumnName("enrol_course_version_id");
        builder.Property(x => x.LastLessonId).HasColumnName("enrol_last_lesson_id");
        builder.Property(x => x.EnrolledAt).HasColumnName("enrol_enrolled_at");
        builder.Property(x => x.CompletedAt).HasColumnName("enrol_completed_at");

        builder.HasIndex(x => new { x.UserId, x.CourseId }).IsUnique().HasDatabaseName("UQ_enrol_enrol_user_id_enrol_course_id");

        builder.Ignore(x => x.IsOpen);
        builder.Ignore(x => x.DomainEvents);
    }
}
