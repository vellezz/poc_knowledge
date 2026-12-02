namespace Materials.Application.BuildingBlocks;

public sealed class ConcurrencyConflictException(Exception innerException)
    : Exception("Zapis przegrał wyścig z równoczesną zmianą.", innerException);
