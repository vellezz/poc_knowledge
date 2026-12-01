using Materials.Shared.Domain;
using MediatR;

namespace Materials.Catalog.Application.Versions;

/// <summary>Zapis szkicu wersji (<c>PUT /admin/versions/{id}</c>).</summary>
public sealed record SaveVersion(Guid VersionId, byte[] RowVersion, SaveVersionCommand Command, string UserId) : IRequest<Result<SaveResult>>;

/// <summary>Nowa wersja materiału: pusty szkic, kopia albo tłumaczenie (<c>POST /admin/contents/{id}/versions</c>).</summary>
public sealed record CreateVersion(Guid ContentId, string? Language, Guid? FromVersionId, string UserId) : IRequest<Result<VersionCreated>>;

/// <summary>Wersja dla panelu (<c>GET /admin/versions/{id}</c>).</summary>
public sealed record GetVersion(Guid VersionId) : IRequest<Result<VersionDetail>>;

internal sealed class VersionRequestHandlers(ContentVersionService service)
    : IRequestHandler<SaveVersion, Result<SaveResult>>,
      IRequestHandler<CreateVersion, Result<VersionCreated>>,
      IRequestHandler<GetVersion, Result<VersionDetail>>
{
    public Task<Result<SaveResult>> Handle(SaveVersion request, CancellationToken ct)
        => service.SaveAsync(request.VersionId, request.RowVersion, request.Command, request.UserId, ct);

    public Task<Result<VersionCreated>> Handle(CreateVersion request, CancellationToken ct)
        => service.CreateAsync(request.ContentId, request.Language, request.FromVersionId, request.UserId, ct);

    public Task<Result<VersionDetail>> Handle(GetVersion request, CancellationToken ct)
        => service.GetAsync(request.VersionId, ct);
}
