namespace Materials.Activity.Application.Reading;

/// <summary>Pozycja keyset list „moje”: czas sortowania (malejąco) i materiał (remisy).</summary>
public sealed record ActivityKey(DateTimeOffset At, Guid ContentId);
