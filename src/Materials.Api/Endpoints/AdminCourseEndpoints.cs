using System.Security.Claims;
using Materials.Api.Auth;
using Materials.Api.Http;
using Materials.Catalog.Courses;
using Materials.Catalog.Workflow;
using MediatR;

namespace Materials.Api.Endpoints;

/// <summary>
/// Panel redakcyjny: kursy i ich wersje (D5 — tworzy i zapisuje szkic autor, publikuje redaktor, usuwa operator,
/// czyta każda rola panelu). Rolę dla przejścia sprawdza obieg (tabela przejść wspólna z materiałami).
/// </summary>
public static class AdminCourseEndpoints
{
    /// <summary>Limit ciała zapisu wersji kursu: do 50 modułów i 200 identyfikatorów lekcji to kilkanaście KB.</summary>
    public const long SaveBodyLimit = 256 * 1024;

    public sealed record CreateCourseBody(string? Slug);

    public sealed record CreateCourseVersionBody(string? Language, Guid? FromVersionId);

    public static IEndpointRouteBuilder MapAdminCourseEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/admin").RequireAuthorization(Policies.AdminRead);

        admin.MapPost("/courses", async (CreateCourseBody body, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateCourse(body.Slug), ct))
                .ToHttp(id => TypedResults.Created($"/admin/courses/{id}", new { id })))
            .RequireAuthorization(Policies.Author);

        admin.MapGet("/courses", async (string? state, string? language, string? q, string? cursor, int? limit, ISender sender, CancellationToken ct) =>
            (await sender.Send(new ListCourses(state, language, q, cursor, limit), ct)).ToHttp(TypedResults.Ok));

        admin.MapGet("/courses/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetCourse(id), ct)).ToHttp(TypedResults.Ok));

        admin.MapPost("/courses/{id:guid}/versions", async (Guid id, CreateCourseVersionBody body, ClaimsPrincipal user, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateCourseVersion(id, body.Language, body.FromVersionId, user.UserId()), ct))
                .ToHttp(created =>
                {
                    response.Headers.ETag = IfMatch.ETag(created.RowVersion);
                    return TypedResults.Created($"/admin/course-versions/{created.Id}",
                        new { id = created.Id, versionNo = created.VersionNo, rowVersion = Convert.ToBase64String(created.RowVersion) });
                }))
            .RequireAuthorization(Policies.Author);

        admin.MapDelete("/courses/{id:guid}", async (Guid id, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
                (await sender.Send(new DeleteCourse(id, user.UserId()), ct)).ToHttp(_ => TypedResults.NoContent()))
            .RequireAuthorization(Policies.Operator);

        admin.MapGet("/course-versions/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetCourseVersion(id), ct)).ToHttp(version =>
            {
                response.Headers.ETag = $"\"{version.RowVersion}\"";
                return TypedResults.Ok(version);
            }));

        admin.MapPut("/course-versions/{id:guid}", async (Guid id, SaveCourseVersionCommand command, HttpRequest request, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
            {
                if (!IfMatch.TryRead(request, out var rowVersion, out var problem))
                {
                    return problem!;
                }

                return (await sender.Send(new SaveCourseVersion(id, rowVersion, command, user.UserId()), ct)).ToHttp(saved =>
                {
                    request.HttpContext.Response.Headers.ETag = IfMatch.ETag(saved.RowVersion);
                    return TypedResults.Ok(new { rowVersion = Convert.ToBase64String(saved.RowVersion), saved.IsStale });
                });
            })
            .RequireAuthorization(Policies.Author)
            .WithBodySizeLimit(SaveBodyLimit);

        admin.MapPost("/course-versions/{id:guid}/transitions", async (Guid id, AdminWorkflowEndpoints.TransitionBody body, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
            (await sender.Send(new TransitionCourseVersion(id, body.To, body.Comment, user.UserId(), user.FindFirstValue(Policies.Claims.Role) ?? string.Empty), ct))
            .ToHttp(result => TypedResults.Ok(result)));

        admin.MapGet("/course-versions/{id:guid}/workflow-log", async (Guid id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetCourseWorkflowLog(id), ct)).ToHttp(items => TypedResults.Ok(new { items })));

        return app;
    }
}
