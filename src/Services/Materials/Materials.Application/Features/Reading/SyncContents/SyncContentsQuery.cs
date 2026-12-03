using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Reading.SyncContents;

public sealed record SyncContentsQuery(string? Experience, string? Language, string? Since) : IRequest<Result<SyncResult>>;
