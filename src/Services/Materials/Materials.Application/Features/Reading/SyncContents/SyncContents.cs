using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Reading.SyncContents;

[RequiresScope(MaterialsScopes.CatalogRead)]
public sealed record SyncContents(ExperienceCode? Experience, LanguageCode? Language, string? Since) : IRequest<Result<SyncResult>>;
