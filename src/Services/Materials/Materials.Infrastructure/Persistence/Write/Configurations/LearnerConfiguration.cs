using System.Text.Json;
using Materials.Domain.Library.Learners;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

/// <summary>
/// Uczestnik kursów (<c>lrner_learner</c>): jeden wiersz na użytkownika, ukończone materiały i obserwowane kursy jako listy JSON
/// w kolumnach tego wiersza — każda zmiana zmienia wiersz i jego wersję (szeregowanie rozstrzygnięć o ukończeniu kursu).
/// </summary>
internal sealed class LearnerConfiguration : IEntityTypeConfiguration<Learner>
{
    public void Configure(EntityTypeBuilder<Learner> builder)
    {
        builder.ToTable("lrner_learner", "materials");

        builder.HasKey(x => x.Id).HasName("PK_lrner_learner");

        builder.Property(x => x.Id).HasColumnName("lrner_id").HasConversion(IdConversions.LearnerId).ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("lrner_user_id").HasMaxLength(64).HasConversion(IdConversions.UserId);
        builder.Property<List<CompletedContent>>("_completedContents").HasColumnName("lrner_completed_contents")
            .HasConversion(JsonList<CompletedContent>(), JsonListComparer<CompletedContent>());
        builder.Property<List<FollowedCourse>>("_followedCourses").HasColumnName("lrner_followed_courses")
            .HasConversion(JsonList<FollowedCourse>(), JsonListComparer<FollowedCourse>());
        builder.Property<byte[]>("RowVersion").HasColumnName("lrner_row_version").IsRowVersion().IsRequired();

        builder.HasIndex(x => x.UserId).IsUnique().HasDatabaseName("UQ_lrner_lrner_user_id");

        builder.Ignore(x => x.CompletedContents);
        builder.Ignore(x => x.FollowedCourses);
        builder.Ignore(x => x.DomainEvents);
    }

    private static ValueConverter<List<T>, string> JsonList<T>()
        => new(list => JsonSerializer.Serialize(list, JsonSerializerOptions.Web), json => JsonSerializer.Deserialize<List<T>>(json, JsonSerializerOptions.Web) ?? new List<T>());

    private static ValueComparer<List<T>> JsonListComparer<T>()
        => new((a, b) => a!.SequenceEqual(b!), list => list.Aggregate(0, (hash, item) => HashCode.Combine(hash, item)), list => list.ToList());
}
