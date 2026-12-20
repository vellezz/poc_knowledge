using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Contents.CountContents;

/// <summary>The filters are those of the list; without them everything is counted.</summary>
public sealed record CountContentsQuery(
    string? Language = null, string? Type = null, string? Experience = null, string? Tag = null, bool? Stale = null, bool? ReviewOverdue = null, string? Q = null, bool? Mine = null)
    : IRequest<Result<ContentCounts>>;
