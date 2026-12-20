using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Domain.BuildingBlocks;

namespace Materials.Application.Features.Library.ClientEvents.ForgetOldClientEvents;

/// <summary>Forgets up to <paramref name="AtMost"/> identifiers of events received longer ago than <paramref name="KeepFor"/>; answers how many went.</summary>
public sealed record ForgetOldClientEventsCommand(TimeSpan KeepFor, int AtMost) : ICommand<Result<int>>;
