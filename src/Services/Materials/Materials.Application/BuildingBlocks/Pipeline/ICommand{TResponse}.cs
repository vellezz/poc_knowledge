using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.BuildingBlocks.Pipeline;

public interface ICommand<TResponse> : IRequest<TResponse>
    where TResponse : IResultFactory<TResponse>;
