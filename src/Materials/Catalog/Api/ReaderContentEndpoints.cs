using Materials.Catalog.Application.Features.Reading;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;

namespace Materials.Catalog.Api;

/// <summary>
/// Materiały dla aplikacji (przez BFF): lista, szczegóły z ETagiem, wiele naraz, paczka offline, synchronizacja.
/// Token z claimem <c>experience</c>, język z <c>Accept-Language</c> (<see cref="RequestContext"/>).
/// </summary>
public static class ReaderContentEndpoints
{
    public sealed record BatchBody(IReadOnlyList<Guid>? Ids, IReadOnlyList<string>? Slugs);

    public static IEndpointRouteBuilder MapReaderContentEndpoints(this IEndpointRouteBuilder app)
    {
        var v1 = app.MapReaderGroup();

        v1.MapGet("/contents", async (string? type, string? tag, string? level, string? ageBand, string? sort, string? cursor, int? limit,
                HttpContext http, ISender sender, CancellationToken ct) =>
            (await sender.Send(new ListPublishedContents(RequestContext.Of(http),
                new ContentListQuery(type, tag, level, ageBand, sort, cursor, limit)), ct)).ToHttp(ReaderResponses.Ok));

        v1.MapGet("/contents/{slug}", async (string slug, HttpContext http, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetPublishedContent(RequestContext.Of(http), slug), ct)).ToHttp(detail => ReaderResponses.WithETag(http, detail)));

        v1.MapPost("/contents/batch", async (BatchBody body, HttpContext http, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetContentBatch(RequestContext.Of(http), body.Ids, body.Slugs), ct)).ToHttp(ReaderResponses.Ok));

        v1.MapGet("/contents/{slug}/offline", async (string slug, HttpContext http, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetOfflinePackage(RequestContext.Of(http), slug), ct)).ToHttp(ReaderResponses.Ok));

        v1.MapGet("/sync", async (string? since, HttpContext http, ISender sender, CancellationToken ct) =>
            (await sender.Send(new SyncContents(RequestContext.Of(http), since), ct)).ToHttp(ReaderResponses.Ok));

        return app;
    }
}
