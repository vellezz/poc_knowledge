using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Materials.Shared.Outbox;

public static class OutboxExtensions
{
    /// <summary>
    /// Dopisuje zdarzenie do outboxa bieżącego kontekstu. Zapis następuje przy <c>SaveChanges</c>,
    /// czyli w tej samej transakcji co zmiana danych.
    /// </summary>
    public static OutboxMessage AddOutbox<T>(this DbContext db, T message) where T : notnull
    {
        var row = new OutboxMessage
        {
            Id = Guid.CreateVersion7(),
            Type = typeof(T).Name,
            Payload = JsonSerializer.Serialize(message, JsonSerializerOptions.Web),
            CreatedAt = DateTimeOffset.UtcNow,
        };
        db.Set<OutboxMessage>().Add(row);
        return row;
    }
}
