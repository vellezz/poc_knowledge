using System.Collections.Concurrent;
using System.Reflection;
using Materials.Application.BuildingBlocks.Security;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.BuildingBlocks.Pipeline;

/// <summary>
/// Drugie zachowanie potoku: żądanie oznaczone <see cref="AllowAnonymousRequestAttribute"/> przechodzi bez sprawdzeń; każde
/// inne wymaga uwierzytelnionego użytkownika i zakresu z <see cref="RequiresScopeAttribute"/>. Uprawnienia do konkretnego
/// zasobu (np. operacji obiegu) sprawdza agregat, a właściciela danych „moje” — handler (<c>RequireUserId</c>).
/// </summary>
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
