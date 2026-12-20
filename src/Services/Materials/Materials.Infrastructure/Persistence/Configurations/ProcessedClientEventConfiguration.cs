using Materials.Domain.Library.ClientEvents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Configurations;

internal sealed class ProcessedClientEventConfiguration : IEntityTypeConfiguration<ProcessedClientEvent>
{
    public void Configure(EntityTypeBuilder<ProcessedClientEvent> builder)
    {
        builder.ToTable("pcevt_processed_client_event");

        builder.HasKey(x => x.Id).HasName("PK_pcevt_processed_client_event");

        builder.Property(x => x.Id).HasColumnName("pcevt_id").ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("pcevt_user_id").HasMaxLength(64);
        builder.Property(x => x.ClientEventId).HasColumnName("pcevt_client_event_id");
        builder.Property(x => x.ReceivedAt).HasColumnName("pcevt_received_at");

        builder.HasIndex(x => new { x.UserId, x.ClientEventId }).IsUnique().HasDatabaseName("UQ_pcevt_pcevt_user_id_pcevt_client_event_id");

        builder.HasIndex(x => x.ReceivedAt).HasDatabaseName("IX_pcevt_pcevt_received_at");

    }
}
