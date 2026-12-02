using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using MediatR;

namespace Materials.Application.Features.Reading.GetOfflinePackage;

[RequiresScope(MaterialsScopes.CatalogRead)]
public sealed record GetOfflinePackage(ExperienceCode? Experience, LanguageCode? Language, string Slug) : IRequest<Result<OfflinePackage>>;
