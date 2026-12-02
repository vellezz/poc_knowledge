namespace Materials.Infrastructure.Features.Library;

/// <summary>Pozycja keyset list „moje”: czas sortowania (malejąco) i materiał (remisy).</summary>
internal sealed record ActivityKey(DateTimeOffset At, Guid ContentId);
