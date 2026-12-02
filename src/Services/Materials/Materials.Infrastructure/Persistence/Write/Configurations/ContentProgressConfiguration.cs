using Materials.Domain.Library.Progress;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

/// <summary>
/// Postęp w materiale (<c>ucsta_user_content_state</c>) z pozycjami w językach (<c>ucpos_user_content_position</c>, wiersze
/// podrzędne tego samego agregatu: klucz obcy do <c>ucsta_id</c>). Oba wiersze mają własną wersję wiersza: pozycja może zmienić
/// się bez zmiany wiersza postępu. <c>ucsta_required_quizzes_passed</c> ma domyślne 0 (wiersze wstawiane poza agregatem, np. w testach).
/// </summary>
internal sealed class ContentProgressConfiguration : IEntityTypeConfiguration<ContentProgress>
{
    public const string RowVersion = "RowVersion";
    public const string ProgressId = "ProgressId";
    public const string PositionId = "Id";

    public void Configure(EntityTypeBuilder<ContentProgress> builder)
    {
        builder.ToTable("ucsta_user_content_state", "materials", t =>
        {
            t.HasCheckConstraint("CK_ucsta_ucsta_status", "[ucsta_status] IN ('started', 'completed')");
            t.HasCheckConstraint("CK_ucsta_ucsta_progress_percent", "[ucsta_progress_percent] BETWEEN 0 AND 100");
            t.HasCheckConstraint("CK_ucsta_ucsta_max_position", "[ucsta_max_position] >= 0");
            t.HasCheckConstraint("CK_ucsta_ucsta_time_spent_sec", "[ucsta_time_spent_sec] >= 0");
        });

        builder.HasKey(x => x.Id).HasName("PK_ucsta_user_content_state");

        builder.Property(x => x.Id).HasColumnName("ucsta_id").HasConversion(IdConversions.ContentProgressId).ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("ucsta_user_id").HasMaxLength(64).HasConversion(IdConversions.UserId);
        builder.Property(x => x.ContentId).HasColumnName("ucsta_content_id");
        builder.Property(x => x.LastVersionId).HasColumnName("ucsta_last_version_id");
        builder.Property(x => x.ProgressPercent).HasColumnName("ucsta_progress_percent");
        builder.Property(x => x.MaxPosition).HasColumnName("ucsta_max_position");
        builder.Property(x => x.TimeSpentSec).HasColumnName("ucsta_time_spent_sec");
        builder.Property(x => x.Status).HasColumnName("ucsta_status").HasMaxLength(16)
            .HasConversion(v => v.ToString().ToLowerInvariant(), v => Enum.Parse<UserContentStatus>(v, true));
        builder.Property(x => x.FirstOpenedAt).HasColumnName("ucsta_first_opened_at");
        builder.Property(x => x.LastActivityAt).HasColumnName("ucsta_last_activity_at");
        builder.Property(x => x.ReadingThresholdMetAt).HasColumnName("ucsta_reading_threshold_met_at");
        builder.Property(x => x.RequiredQuizzesPassed).HasColumnName("ucsta_required_quizzes_passed")
            .HasDefaultValue(0, "DF_ucsta_ucsta_required_quizzes_passed");
        builder.Property(x => x.CompletedAt).HasColumnName("ucsta_completed_at");
        builder.Property(x => x.ClientUpdatedAt).HasColumnName("ucsta_client_updated_at");
        builder.Property<byte[]>(RowVersion).HasColumnName("ucsta_row_version").IsRowVersion().IsRequired();

        builder.HasIndex(x => new { x.UserId, x.ContentId }).IsUnique().HasDatabaseName("UQ_ucsta_ucsta_user_id_ucsta_content_id");

        builder.HasMany(x => x.Positions).WithOne().HasForeignKey(ProgressId).HasConstraintName("FK_ucpos_ucsta_id").OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Positions).AutoInclude();

        builder.Ignore(x => x.DomainEvents);
    }
}
