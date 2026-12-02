using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Fizjo.Bff.Tests.Infrastructure;

/// <summary>Host BFF-a fizjo w pamięci (środowisko <c>Testing</c>, klucz testowy tokenów) z atrapą serwisu.</summary>
public sealed class FizjoBffHost(StubDownstream downstream) : WebApplicationFactory<Program>
{
    /// <summary>Klient z podanym tokenem i nagłówkiem <c>Accept-Language</c>.</summary>
    public HttpClient Client(string token, string acceptLanguage = "pl")
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", acceptLanguage);
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Auth:Authority", TestTokens.Issuer);
        builder.UseSetting("Auth:Audiences:0", TestTokens.BffAudience);
        builder.UseSetting("Auth:SigningKey", TestTokens.SigningKey);
        builder.UseSetting("Downstream:Materials:BaseAddress", "http://materials.test");
        builder.ConfigureTestServices(services =>
            services.AddHttpClient("Materials").ConfigurePrimaryHttpMessageHandler(() => downstream));
    }
}
