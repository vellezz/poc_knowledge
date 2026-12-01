using Materials.Catalog.Api;
using Materials.ContextMap.Features.MyCourses;
using Materials.ContextMap.Features.MyLibrary;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;

namespace Materials.ContextMap;

/// <summary>
/// Odczyty aktywności użytkownika (przez BFF experience): ulubione, historia, „kontynuuj”, stan materiału i kursy.
/// Token czytelnika z <c>sub</c> (<see cref="ActivityUser"/>: 403 bez jednego experience, 401 bez <c>sub</c>) i język
/// z <c>Accept-Language</c> (<see cref="RequestContext"/>); każda pozycja przechodzi przez widoczność Katalogu.
/// </summary>
public static class MyActivityEndpoints
{
    public static IEndpointRouteBuilder MapMyActivityEndpoints(this IEndpointRouteBuilder app)
    {
        var me = app.MapGroup("/v1/me")
            .RequireAuthorization(Policies.Reader)
            .AddEndpointFilter(ActivityUser.Filter)
            .AddEndpointFilter(RequestContext.Filter);

        me.MapGet("/favorites", async (string? cursor, int? limit, HttpContext http, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetMyFavorites(RequestContext.Of(http), ActivityUser.Of(http).UserId, cursor, limit), ct))
            .ToHttp(ReaderResponses.Ok));

        me.MapGet("/history", async (string? status, string? cursor, int? limit, HttpContext http, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetMyHistory(RequestContext.Of(http), ActivityUser.Of(http).UserId, status, cursor, limit), ct))
            .ToHttp(ReaderResponses.Ok));

        me.MapGet("/continue", async (int? limit, HttpContext http, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetMyContinue(RequestContext.Of(http), ActivityUser.Of(http).UserId, limit), ct))
            .ToHttp(ReaderResponses.Ok));

        me.MapGet("/contents/{contentId:guid}/state", async (Guid contentId, HttpContext http, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetMyContentState(RequestContext.Of(http), ActivityUser.Of(http).UserId, contentId), ct))
            .ToHttp(ReaderResponses.Ok));

        me.MapGet("/courses", async (HttpContext http, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetMyCourses(RequestContext.Of(http), ActivityUser.Of(http).UserId), ct))
            .ToHttp(ReaderResponses.Ok));

        me.MapGet("/courses/{courseId:guid}", async (Guid courseId, HttpContext http, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetMyCourse(RequestContext.Of(http), ActivityUser.Of(http).UserId, courseId), ct))
            .ToHttp(ReaderResponses.Ok));

        return app;
    }
}
