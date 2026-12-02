using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Workflow;

/// <summary>Stan wersji kursu po operacji obiegu (odpowiedź operacji), jak <see cref="GetVersionState"/>.</summary>
public sealed record GetCourseVersionState(Guid VersionId) : IRequest<Result<TransitionResult>>;
