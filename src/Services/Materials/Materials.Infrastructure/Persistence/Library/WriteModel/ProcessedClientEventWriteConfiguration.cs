using Materials.Domain.Library.ClientEvents;
using Materials.Infrastructure.Persistence.Library.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Materials.Infrastructure.Persistence.Library.WriteModel;

internal sealed class ProcessedClientEventWriteConfiguration : IEntityTypeConfiguration<ProcessedClientEvent>
{
    public void Configure(EntityTypeBuilder<ProcessedClientEvent> builder)
    {
        builder.ToTable("pcevt_processed_client_event", "activity");

        builder.HasKey(x => x.Id).HasName("PK_pcevt_processed_client_event");

        builder.Property(x => x.Id).HasColumnName("pcevt_id").HasConversion(IdConversions.ProcessedClientEventId).ValueGeneratedNever();
        builder.Property(x => x.UserId).HasColumnName("pcevt_user_id").HasMaxLength(64).HasConversion(IdConversions.UserId);
        builder.Property(x => x.ClientEventId).HasColumnName("pcevt_client_event_id");
        builder.Property(x => x.ReceivedAt).HasColumnName("pcevt_received_at");

        builder.HasIndex(x => new { x.UserId, x.ClientEventId }).IsUnique().HasDatabaseName(ProcessedClientEventConfiguration.UniqueIndex);

        builder.Ignore(x => x.DomainEvents);
    }
}
