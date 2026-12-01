using System.Security.Claims;
using Materials.Catalog.Application.Features.Workflow;
using Materials.Shared.Auth;
using Materials.Shared.Http;
using MediatR;

namespace Materials.Catalog.Api;

/// <summary>
/// Panel redakcyjny: obieg wersji, dziennik, lista do przeglądu, porównanie i miękkie usunięcie materiału.
/// Rolę dla przejścia sprawdza obieg (tabela przejść), bo zależy od przejścia; odczyty są dla każdej roli panelu.
/// </summary>
public static class AdminWorkflowEndpoints
{
    public sealed record TransitionBody(string? To, string? Comment);

    public static IEndpointRouteBuilder MapAdminWorkflowEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/admin").RequireAuthorization(Policies.AdminRead);

        admin.MapPost("/versions/{id:guid}/transitions", async (Guid id, TransitionBody body, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
            (await sender.Send(new TransitionVersion(id, body.To, body.Comment, user.UserId(), user.FindFirstValue(Policies.Claims.Role) ?? string.Empty), ct))
            .ToHttp(result => TypedResults.Ok(result)));

        admin.MapGet("/versions/{id:guid}/workflow-log", async (Guid id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetWorkflowLog(id), ct)).ToHttp(items => TypedResults.Ok(new { items })));

        admin.MapGet("/review-due", async (string? before, string? cursor, int? limit, ISender sender, CancellationToken ct) =>
            (await sender.Send(new ListReviewDue(before, cursor, limit), ct)).ToHttp(TypedResults.Ok));

        admin.MapGet("/versions/compare", async (Guid? left, Guid? right, ISender sender, CancellationToken ct) =>
            (await sender.Send(new CompareVersions(left, right), ct)).ToHttp(TypedResults.Ok));

        admin.MapDelete("/contents/{id:guid}", async (Guid id, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
                (await sender.Send(new DeleteContent(id, user.UserId()), ct)).ToHttp(_ => TypedResults.NoContent()))
            .RequireAuthorization(Policies.Operator);

        return app;
    }
}
