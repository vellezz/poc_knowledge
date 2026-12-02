using Materials.Application;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Features.Contents.CreateContent;
using Materials.IntegrationTests.Infrastructure;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using static Materials.IntegrationTests.Catalog.AdminApi;

namespace Materials.IntegrationTests.Catalog;

/// <summary>
/// Tożsamość poza żądaniem HTTP: zakres bez kontekstu HTTP to nieuwierzytelniony użytkownik bez zakresów (odmowa zamknięta),
/// a tożsamość systemową dostaje tylko zakres przetwarzania, który ją jawnie przyjmie (konsument, procesor outboxa).
/// </summary>
[Collection("app")]
public class CurrentUserTests(MaterialsAppFixture fixture) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await fixture.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_scope_without_an_http_request_is_an_unauthenticated_user_without_scopes_and_is_refused()
    {
        await using var scope = fixture.CreateScope();

        var user = scope.ServiceProvider.GetRequiredService<ICurrentUser>();
        (user.IsAuthenticated, user.Subject, user.HasScope(MaterialsScopes.ContentWrite)).Should().Be((false, (string?)null, false));
        var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new CreateContent("sen", "article"), Ct);
        result.Failure!.Code.Should().Be("forbidden");
    }

    [Fact]
    public async Task A_processing_scope_that_takes_the_system_identity_is_allowed()
    {
        await using var scope = fixture.CreateScope();
        scope.ServiceProvider.GetRequiredService<ProcessingIdentity>().UseSystemIdentity();

        scope.ServiceProvider.GetRequiredService<ICurrentUser>().Should().BeSameAs(SystemCurrentUser.Instance);
        var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new CreateContent("sen", "article"), Ct);
        result.IsSuccess.Should().BeTrue();
    }
}
