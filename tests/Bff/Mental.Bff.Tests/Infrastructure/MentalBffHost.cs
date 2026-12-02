using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Mental.Bff.Tests.Infrastructure;

public sealed class MentalBffHost(StubDownstream downstream, params (string Key, string Value)[] settings) : WebApplicationFactory<Program>
{
    public const string ServiceAddress = "http://materials.test";

    public HttpClient Client(string? acceptLanguage = "pl") => ClientWithToken(TestTokens.For(), acceptLanguage);

    public HttpClient ClientWithToken(string? token, string? acceptLanguage = "pl")
    {
        var client = CreateClient();
        if (token is not null)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (acceptLanguage is not null)
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", acceptLanguage);
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Auth:Authority", TestTokens.Issuer);
        builder.UseSetting("Auth:Audiences:0", TestTokens.BffAudience);
        builder.UseSetting("Auth:SigningKey", TestTokens.SigningKey);
        builder.UseSetting("Downstream:Materials:BaseAddress", ServiceAddress);
        builder.UseSetting("Downstream:Materials:Resilience:Retry:Delay", "00:00:00.010");
        foreach (var (key, value) in settings)
            builder.UseSetting(key, value);
        builder.ConfigureTestServices(services =>
            services.AddHttpClient("Materials").ConfigurePrimaryHttpMessageHandler(() => downstream));
    }
}
