using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using MediatR;

namespace Materials.Application.Features.Reading.GetOfflinePackage;

public sealed record GetOfflinePackageQuery(ExperienceCode? Experience, LanguageCode? Language, string Slug) : IRequest<Result<OfflinePackage>>;
