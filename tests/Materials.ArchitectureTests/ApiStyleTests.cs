using System.Reflection;

namespace Materials.ArchitectureTests;

public class ApiStyleTests
{
    private static Assembly Service => typeof(Program).Assembly;

    private static readonly string[] MinimalApiTypes =
    [
        "Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions",
        "Microsoft.AspNetCore.Routing.EndpointRouteBuilderExtensions",
        "Microsoft.AspNetCore.Builder.FallbackEndpointRouteBuilderExtensions",
        "Microsoft.AspNetCore.Http.EndpointFilterExtensions",
        "Microsoft.AspNetCore.Routing.RouteGroupBuilder",
        "Microsoft.AspNetCore.Builder.RouteHandlerBuilder",
    ];

    [Fact]
    public void No_minimal_api_endpoint_is_mapped()
        => CallSites.Of(Service)
            .Where(c => MinimalApiTypes.Contains(c.DeclaringNamespace + "." + c.DeclaringType))
            .Select(c => $"{c.Caller} -> {c.DeclaringType}.{c.Method}")
            .Distinct()
            .Should().BeEmpty();
}
