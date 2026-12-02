using System.Collections.Concurrent;
using System.Reflection;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.BuildingBlocks.Pipeline;

internal sealed class AuthorizationBehavior<TRequest, TResponse>(ICurrentUser currentUser) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : IResultFactory<TResponse>
{
    private static readonly ConcurrentDictionary<Type, (bool Anonymous, string? Scope)> Requirements = new();

    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var (anonymous, scope) = Requirements.GetOrAdd(typeof(TRequest), static type => (
            type.GetCustomAttribute<AllowAnonymousRequestAttribute>() is not null,
            type.GetCustomAttribute<RequiresScopeAttribute>()?.Scope));
        if (anonymous) return next(cancellationToken);
        if (!currentUser.IsAuthenticated) return Task.FromResult(TResponse.FromFailure(AuthorizationFailures.Unauthenticated));
        if (scope is not null && !currentUser.HasScope(scope)) return Task.FromResult(TResponse.FromFailure(AuthorizationFailures.MissingScope(scope)));
        return next(cancellationToken);
    }
}
