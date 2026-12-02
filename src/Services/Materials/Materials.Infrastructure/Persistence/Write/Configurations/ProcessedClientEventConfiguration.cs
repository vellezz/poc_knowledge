using Materials.Domain.Library.ClientEvents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Write.Configurations;

internal sealed class ProcessedClientEventConfiguration : IEntityTypeConfiguration<ProcessedClientEvent>
{
    /// <summary>Indeks, którego naruszenie oznacza powtórnie wysłane zdarzenie (<c>duplicate</c>).</summary>
    public const string UniqueIndex = "UQ_pcevt_pcevt_user_id_pcevt_client_event_id";

    public void Configure(EntityTypeBuilder<ProcessedClientEvent> builder)
    {
        builder.ToTable("pcevt_processed_client_event", "materials");

        builder.HasKey(x => x.Id).HasName("PK_pcevt_processed_client_event");

        builder.Property(x => x.Id).HasColumnName("pcevt_id").HasConversion(IdConversions.ProcessedClientEventId).ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("pcevt_user_id").HasMaxLength(64).HasConversion(IdConversions.UserId);
        builder.Property(x => x.ClientEventId).HasColumnName("pcevt_client_event_id");
        builder.Property(x => x.ReceivedAt).HasColumnName("pcevt_received_at");

        builder.HasIndex(x => new { x.UserId, x.ClientEventId }).IsUnique().HasDatabaseName(UniqueIndex);

        builder.Ignore(x => x.DomainEvents);
    }
}
