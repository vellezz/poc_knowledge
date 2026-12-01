using Materials.Catalog.Application.Features.Reading;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;

namespace Materials.Catalog.Api;

/// <summary>
/// Zapytanie w drugą stronę: dla czytelnika (BFF, sekcja „Tu zdobędziesz tę wiedzę”) — opublikowane materiały wskazujące
/// kod; dla panelu (wycofywanie quizu, medium) — wszystkie wersje używające kodu.
/// </summary>
public static class ReferenceEndpoints
{
    public static IEndpointRouteBuilder MapReferenceEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapReaderGroup().MapGet("/references", async (string? kind, string? code, string? role, string? cursor, int? limit,
                HttpContext http, ISender sender, CancellationToken ct) =>
            (await sender.Send(new FindReferencingContents(RequestContext.Of(http), kind, code, role, cursor, limit), ct)).ToHttp(ReaderResponses.Ok));

        app.MapGroup("/admin").RequireAuthorization(Policies.AdminRead)
            .MapGet("/where-used", async (string? kind, string? code, ISender sender, CancellationToken ct) =>
                (await sender.Send(new FindWhereUsed(kind, code), ct)).ToHttp(items => TypedResults.Ok(new { items })));

        return app;
    }
}
