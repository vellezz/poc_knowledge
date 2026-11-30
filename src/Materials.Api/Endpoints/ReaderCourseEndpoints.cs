using Materials.Api.Auth;
using Materials.Api.Http;
using Materials.Catalog.Reading;
using MediatR;

namespace Materials.Api.Endpoints;

/// <summary>Kursy dla aplikacji (przez BFF): lista i szczegóły z modułami i widocznymi lekcjami (z ETagiem).</summary>
public static class ReaderCourseEndpoints
{
    public static IEndpointRouteBuilder MapReaderCourseEndpoints(this IEndpointRouteBuilder app)
    {
        var v1 = app.MapReaderGroup();

        v1.MapGet("/courses", async (string? tag, string? level, string? ageBand, string? sort, string? cursor, int? limit,
                HttpContext http, ISender sender, CancellationToken ct) =>
            (await sender.Send(new ListPublishedCourses(RequestContext.Of(http),
                new CourseListQuery(tag, level, ageBand, sort, cursor, limit)), ct)).ToHttp(ReaderResponses.Ok));

        v1.MapGet("/courses/{slug}", async (string slug, HttpContext http, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetPublishedCourse(RequestContext.Of(http), slug), ct)).ToHttp(detail => ReaderResponses.WithETag(http, detail)));

        return app;
    }
}
