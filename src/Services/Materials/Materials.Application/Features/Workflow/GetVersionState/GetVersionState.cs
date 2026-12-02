using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Workflow;

/// <summary>
/// Stan wersji materiału po operacji obiegu (odpowiedź operacji): stan, <c>PublishedAt</c> i <c>rowVersion</c> nadany przez
/// bazę. Czyta wiersz wersji niezależnie od materiału — operacja, która się udała, nie kończy się 404, gdy równoległe
/// usunięcie materiału zatwierdziło się tuż po niej.
/// </summary>
public sealed record GetVersionState(Guid VersionId) : IRequest<Result<TransitionResult>>;
