using System.Security.Claims;
using Materials.Catalog.Application.Features.Contents;
using Materials.Catalog.Application.Features.Versions;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;

namespace Materials.Catalog.Api;

/// <summary>Panel redakcyjny: materiały i wersje (D5 — tworzy i zapisuje szkic autor, czyta każda rola panelu).</summary>
public static class AdminContentEndpoints
{
    /// <summary>Limit ciała zapisu wersji: treść ma najwyżej 1 000 000 znaków, reszta komendy jest mała.</summary>
    public const long SaveBodyLimit = 2 * 1024 * 1024;

    public sealed record CreateContentBody(string? Slug, string? Type);

    public sealed record CreateVersionBody(string? Language, Guid? FromVersionId);

    public static IEndpointRouteBuilder MapAdminContentEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/admin").RequireAuthorization(Policies.AdminRead);

        admin.MapPost("/contents", async (CreateContentBody body, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateContent(body.Slug, body.Type), ct))
                .ToHttp(id => TypedResults.Created($"/admin/contents/{id}", new { id })))
            .RequireAuthorization(Policies.Author);

        admin.MapGet("/contents", async (string? state, string? language, string? q, string? cursor, int? limit, ISender sender, CancellationToken ct) =>
            (await sender.Send(new ListContents(state, language, q, cursor, limit), ct)).ToHttp(TypedResults.Ok));

        admin.MapGet("/contents/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetContent(id), ct)).ToHttp(TypedResults.Ok));

        admin.MapPost("/contents/{id:guid}/versions", async (Guid id, CreateVersionBody body, ClaimsPrincipal user, HttpResponse response, ISender sender, CancellationToken ct) =>
                (await sender.Send(new CreateVersion(id, body.Language, body.FromVersionId, user.UserId()), ct))
                .ToHttp(created =>
                {
                    response.Headers.ETag = IfMatch.ETag(created.RowVersion);
                    return TypedResults.Created($"/admin/versions/{created.Id}",
                        new { id = created.Id, versionNo = created.VersionNo, rowVersion = Convert.ToBase64String(created.RowVersion) });
                }))
            .RequireAuthorization(Policies.Author);

        admin.MapGet("/versions/{id:guid}", async (Guid id, HttpResponse response, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetVersion(id), ct)).ToHttp(version =>
            {
                response.Headers.ETag = $"\"{version.RowVersion}\"";
                return TypedResults.Ok(version);
            }));

        admin.MapPut("/versions/{id:guid}", async (Guid id, SaveVersionCommand command, HttpRequest request, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
            {
                if (!IfMatch.TryRead(request, out var rowVersion, out var problem))
                {
                    return problem!;
                }

                return (await sender.Send(new SaveVersion(id, rowVersion, command, user.UserId()), ct)).ToHttp(saved =>
                {
                    request.HttpContext.Response.Headers.ETag = IfMatch.ETag(saved.RowVersion);
                    return TypedResults.Ok(new { rowVersion = Convert.ToBase64String(saved.RowVersion), saved.BodyMarkdown, saved.IsStale });
                });
            })
            .RequireAuthorization(Policies.Author)
            .WithBodySizeLimit(SaveBodyLimit);

        return app;
    }
}
