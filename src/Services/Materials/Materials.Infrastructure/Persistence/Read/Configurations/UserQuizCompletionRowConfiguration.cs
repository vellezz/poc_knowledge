using Materials.Infrastructure.Persistence.Read.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Read.Configurations;

internal sealed class UserQuizCompletionRowConfiguration : IEntityTypeConfiguration<UserQuizCompletionRow>
{
    public void Configure(EntityTypeBuilder<UserQuizCompletionRow> builder)
    {
        builder.ToTable("uqcom_user_quiz_completion", "materials");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).HasColumnName("uqcom_id");
        builder.Property(x => x.UserId).HasColumnName("uqcom_user_id").HasMaxLength(64);
        builder.Property(x => x.QuizId).HasColumnName("uqcom_quiz_id");
        builder.Property(x => x.CompletedAt).HasColumnName("uqcom_completed_at");
    }
}
