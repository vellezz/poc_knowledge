using Materials.Catalog.Application.Features.Search;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;

namespace Materials.Catalog.Api;

/// <summary>
/// Wyszukiwanie dla czytelnika (experience z tokenu, język z <c>Accept-Language</c>; nigdy z parametrów) oraz
/// przebudowa indeksu języka dla operatora.
/// </summary>
public static class SearchEndpoints
{
    public static IEndpointRouteBuilder MapSearchEndpoints(this IEndpointRouteBuilder app)
    {
        var v1 = app.MapReaderGroup();

        v1.MapGet("/search", async (string? q, string? type, string? tag, string? level, string? ageBand, string? cursor, int? limit,
                HttpContext http, ISender sender, CancellationToken ct) =>
            (await sender.Send(new SearchContents(RequestContext.Of(http), q, type, tag, level, ageBand, cursor, limit), ct))
            .ToHttp(ReaderResponses.Ok));

        v1.MapGet("/search/suggest", async (string? q, HttpContext http, ISender sender, CancellationToken ct) =>
            (await sender.Send(new SuggestContents(RequestContext.Of(http), q), ct)).ToHttp(ReaderResponses.Ok));

        app.MapGroup("/admin").RequireAuthorization(Policies.AdminRead)
            .MapPost("/search/reindex", async (string? language, ISender sender, CancellationToken ct) =>
                (await sender.Send(new ReindexSearch(language), ct)).ToHttp(TypedResults.Ok))
            .RequireAuthorization(Policies.Operator);

        return app;
    }
}
