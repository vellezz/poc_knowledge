using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Materials.Infrastructure.Persistence;

/// <summary>
/// <see cref="DateTimeOffset"/> &lt;-&gt; <c>datetime2</c> (UTC), konwencja organizacji (decyzja D20).
/// Zapis: wartość przeliczona na UTC, bez przesunięcia. Odczyt: <see cref="DateTimeOffset"/> z przesunięciem +00:00.
/// </summary>
public sealed class UtcDateTimeOffsetConverter()
    : ValueConverter<DateTimeOffset, DateTime>(
        value => value.UtcDateTime,
        value => new DateTimeOffset(DateTime.SpecifyKind(value, DateTimeKind.Utc)));
