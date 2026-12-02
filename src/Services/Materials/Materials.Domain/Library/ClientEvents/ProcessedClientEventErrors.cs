using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.ClientEvents;

/// <summary>Porażki znacznika zdarzenia klienta.</summary>
public static class ProcessedClientEventErrors
{
    /// <summary>To zdarzenie (ten sam użytkownik i <c>clientEventId</c>) zostało już zastosowane: nic się nie zmienia (<c>duplicate</c>).</summary>
    public static readonly Failure AlreadyApplied = Failure.Conflict("duplicate", "Zdarzenie zostało już zastosowane.");
}
