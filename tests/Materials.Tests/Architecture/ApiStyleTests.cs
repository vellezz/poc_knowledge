using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace Materials.Tests.Architecture;

/// <summary>
/// Styl API serwisu (R4): wyłącznie kontrolery MVC z trasami atrybutowymi pod <c>/v1/</c>; żadnych endpointów minimal API
/// (poza sprawdzeniem zdrowia przez <c>MapHealthChecks</c>, które nie jest endpointem domeny).
/// </summary>
public class ApiStyleTests
{
    private static Assembly Service => typeof(Program).Assembly;

    /// <summary>Typy, których metody mapują endpointy minimal API (<c>MapGet</c>, <c>MapPost</c>, <c>MapGroup</c>, filtry endpointów …).</summary>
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

    [Fact]
    public void Every_controller_action_route_starts_with_v1()
    {
        var controllers = Controllers();
        controllers.Should().NotBeEmpty();

        var routes = controllers.SelectMany(Actions).ToList();
        routes.Should().NotBeEmpty();
        routes.Where(r => !r.Route.StartsWith("/v1/", StringComparison.Ordinal))
            .Select(r => $"{r.Action}: {r.Route}")
            .Should().BeEmpty();
    }

    [Fact]
    public void Every_controller_is_an_api_controller_with_attribute_routes_only()
        => Controllers()
            .SelectMany(c => c.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsSpecialName && m.GetCustomAttribute<NonActionAttribute>() is null)
                .Where(m => c.GetCustomAttribute<ApiControllerAttribute>() is null || !m.GetCustomAttributes<HttpMethodAttribute>().Any())
                .Select(m => $"{c.Name}.{m.Name}"))
            .Should().BeEmpty();

    /// <summary>
    /// <c>JsonBodyFilter</c> traktuje ciało jako wymagane, chyba że parametr ma jawne <c>EmptyBodyBehavior.Allow</c> —
    /// nullowalność typu nie wystarcza. Nullowalny parametr ciała bez <c>Allow</c> byłby więc pułapką (wygląda na opcjonalny).
    /// </summary>
    [Fact]
    public void Every_nullable_body_parameter_explicitly_allows_an_empty_body()
    {
        var nullability = new NullabilityInfoContext();
        var offending = Controllers()
            .SelectMany(c => c.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .SelectMany(m => m.GetParameters().Select(p => (Method: m, Parameter: p)))
            .Where(x => x.Parameter.GetCustomAttribute<FromBodyAttribute>() is { } fromBody
                        ? fromBody.EmptyBodyBehavior != Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow
                        : !IsBoundOtherwise(x.Parameter))
            .Where(x => nullability.Create(x.Parameter).WriteState == NullabilityState.Nullable)
            .Select(x => $"{x.Method.DeclaringType!.Name}.{x.Method.Name}({x.Parameter.Name})")
            .ToList();

        offending.Should().BeEmpty();
    }

    /// <summary>Parametr z jawnym źródłem innym niż ciało albo prosty typ (zapytanie, trasa) — nie jest ciałem.</summary>
    private static bool IsBoundOtherwise(ParameterInfo parameter)
        => parameter.GetCustomAttributes().OfType<Microsoft.AspNetCore.Mvc.ModelBinding.IBindingSourceMetadata>().Any()
           || parameter.ParameterType.IsValueType || parameter.ParameterType == typeof(string)
           || Nullable.GetUnderlyingType(parameter.ParameterType) is not null;

    private static List<Type> Controllers()
        => [.. Service.GetTypes().Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)];

    /// <summary>Pełna trasa każdej akcji: prefiks kontrolera i szablon metody HTTP (albo sam szablon absolutny).</summary>
    private static IEnumerable<(string Action, string Route)> Actions(Type controller)
    {
        var prefixes = controller.GetCustomAttributes<RouteAttribute>(inherit: true).Select(r => r.Template).DefaultIfEmpty(string.Empty).ToList();
        foreach (var method in controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Where(m => !m.IsSpecialName))
        {
            foreach (var http in method.GetCustomAttributes<HttpMethodAttribute>())
            {
                var template = http.Template;
                foreach (var prefix in prefixes)
                {
                    var route = template switch
                    {
                        null or "" => prefix,
                        _ when template.StartsWith("~/", StringComparison.Ordinal) => template[2..],
                        _ when template.StartsWith('/') => template[1..],
                        _ => prefix.Length == 0 ? template : $"{prefix}/{template}",
                    };
                    yield return ($"{controller.Name}.{method.Name}", "/" + route);
                }
            }
        }
    }
}
