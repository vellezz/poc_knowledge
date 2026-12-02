using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Contents.GetContent;

/// <summary>Materiał z listą wersji (<c>GET /v1/editorial/contents/{id}</c>).</summary>
[RequiresScope(MaterialsScopes.ContentRead)]
public sealed record GetContent(Guid ContentId) : IRequest<Result<ContentDetail>>;
