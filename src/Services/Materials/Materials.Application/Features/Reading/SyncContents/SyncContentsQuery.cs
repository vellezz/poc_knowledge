using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Reading.SyncContents;

public sealed record SyncContentsQuery(ExperienceCode? Experience, LanguageCode? Language, string? Since) : IRequest<Result<SyncResult>>;
