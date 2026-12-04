using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.ClientEvents;

public static class ProcessedClientEventErrors
{
    public static readonly Failure AlreadyApplied = Failure.Conflict("duplicate", "Zdarzenie zostało już zastosowane.");
}
