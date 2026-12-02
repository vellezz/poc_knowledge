using System.Collections.Concurrent;
using System.Reflection;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.BuildingBlocks.Pipeline;

/// <summary>
/// Drugie zachowanie potoku: żądanie wymaga uwierzytelnionego użytkownika, a oznaczone <see cref="RequiresScopeAttribute"/> —
/// także zakresu. Uprawnienia do konkretnego zasobu (np. operacji obiegu) sprawdza agregat.
/// </summary>
internal sealed class AuthorizationBehavior<TRequest, TResponse>(ICurrentUser currentUser) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : IResultFactory<TResponse>
{
    private static readonly ConcurrentDictionary<Type, string?> RequiredScopes = new();

    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var scope = RequiredScopes.GetOrAdd(typeof(TRequest), static type => type.GetCustomAttribute<RequiresScopeAttribute>()?.Scope);
        if (!currentUser.IsAuthenticated)
        {
            return Task.FromResult(TResponse.FromFailure(AuthorizationFailures.Unauthenticated));
        }

        if (scope is not null && !currentUser.HasScope(scope))
        {
            return Task.FromResult(TResponse.FromFailure(AuthorizationFailures.MissingScope(scope)));
        }

        return next(cancellationToken);
    }
}
