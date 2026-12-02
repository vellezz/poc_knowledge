using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Outbox;

public static class OutboxExtensions
{
    /// <summary>
    /// Dopisuje zdarzenie do outboxa bieżącego kontekstu. Zapis następuje przy <c>SaveChanges</c>,
    /// czyli w tej samej transakcji co zmiana danych.
    /// </summary>
    public static OutboxMessage AddOutbox<T>(this DbContext db, T message) where T : notnull
    {
        // Typ z wartości, nie z T: wywołanie przez zmienną typu object nadal daje nazwę kontraktu.
        var runtimeType = message.GetType();
        var row = new OutboxMessage
        {
            Id = Guid.CreateVersion7(),
            Type = runtimeType.Name,
            Payload = JsonSerializer.Serialize(message, runtimeType, JsonSerializerOptions.Web),
            CreatedAt = DateTimeOffset.UtcNow,
        };
        db.Set<OutboxMessage>().Add(row);
        return row;
    }
}
