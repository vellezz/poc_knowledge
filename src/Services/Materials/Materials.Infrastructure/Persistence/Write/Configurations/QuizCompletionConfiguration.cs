using Materials.Domain.Library.Quizzes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

internal sealed class QuizCompletionConfiguration : IEntityTypeConfiguration<QuizCompletion>
{
    public void Configure(EntityTypeBuilder<QuizCompletion> builder)
    {
        builder.ToTable("uqcom_user_quiz_completion", "materials");

        builder.HasKey(x => x.Id).HasName("PK_uqcom_user_quiz_completion");

        builder.Property(x => x.Id).HasColumnName("uqcom_id").HasConversion(IdConversions.QuizCompletionId).ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("uqcom_user_id").HasMaxLength(64).HasConversion(IdConversions.UserId);
        builder.Property(x => x.QuizId).HasColumnName("uqcom_quiz_id");
        builder.Property(x => x.CompletedAt).HasColumnName("uqcom_completed_at");
        builder.Property<byte[]>("RowVersion").HasColumnName("uqcom_row_version").IsRowVersion().IsRequired();

        builder.HasIndex(x => new { x.UserId, x.QuizId }).IsUnique().HasDatabaseName("UQ_uqcom_uqcom_user_id_uqcom_quiz_id");

        builder.Ignore(x => x.DomainEvents);
    }
}
