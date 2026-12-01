using Materials.Activity.Application.Privacy;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;

namespace Materials.Activity.Api;

/// <summary>Wywołania techniczne innych serwisów (token ze <c>scope</c> zawierającym <c>materials.internal</c>).</summary>
public static class InternalEndpoints
{
    public static IEndpointRouteBuilder MapInternalEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/internal").RequireAuthorization(Policies.Internal);

        // RODO: twarde usunięcie danych użytkownika z Aktywności; nieznany użytkownik to też 204.
        group.MapDelete("/users/{userId}/data", async (string userId, ISender sender, CancellationToken ct) =>
            (await sender.Send(new EraseUserData(userId), ct)).ToHttp(_ => Results.NoContent()));

        return app;
    }
}
