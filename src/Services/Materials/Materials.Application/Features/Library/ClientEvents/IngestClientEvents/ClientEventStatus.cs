namespace Materials.Application.Features.Library.ClientEvents.IngestClientEvents;

public static class ClientEventStatus
{
    /// <summary>Zastosowane i zapisane w <c>ProcessedClientEvent</c>.</summary>
    public const string Applied = "applied";

    /// <summary>To zdarzenie (ten sam użytkownik i <c>clientEventId</c>) zostało już zastosowane; nic się nie zmieniło.</summary>
    public const string Duplicate = "duplicate";

    /// <summary>Bez skutku i bez zapisu (można je wysłać ponownie, np. poprawione); powód w <c>reason</c>.</summary>
    public const string Ignored = "ignored";
}
