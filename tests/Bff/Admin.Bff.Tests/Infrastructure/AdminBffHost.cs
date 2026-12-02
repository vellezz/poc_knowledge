using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Admin.Bff.Tests.Infrastructure;

/// <summary>
/// Host BFF-a panelu w pamięci (środowisko <c>Testing</c>, klucz testowy tokenów) z atrapą serwisu jako główną obsługą
/// klienta serwisu; odstęp ponowień skrócony do 10 ms.
/// </summary>
public sealed class AdminBffHost(StubDownstream downstream) : WebApplicationFactory<Program>
{
    /// <summary>Klient z ważnym tokenem redaktora.</summary>
    public HttpClient Client()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.For());
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Auth:Authority", TestTokens.Issuer);
        builder.UseSetting("Auth:Audiences:0", TestTokens.BffAudience);
        builder.UseSetting("Auth:SigningKey", TestTokens.SigningKey);
        builder.UseSetting("Downstream:Materials:BaseAddress", "http://materials.test");
        builder.UseSetting("Downstream:Materials:Resilience:Retry:Delay", "00:00:00.010");
        builder.ConfigureTestServices(services =>
            services.AddHttpClient("Materials").ConfigurePrimaryHttpMessageHandler(() => downstream));
    }
}
