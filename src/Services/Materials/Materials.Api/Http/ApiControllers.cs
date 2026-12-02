using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using HttpJsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace Materials.Api.Http;

public static class ApiControllers
{
    public const int JsonMaxDepth = 64;

    public static IServiceCollection AddApiControllers(this IServiceCollection services)
    {
        services.AddControllers(options =>
            {
                options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
                options.ModelValidatorProviders.Clear();
                options.ModelBinderProviders.Insert(0, new QueryValueModelBinderProvider());
                options.Filters.Add(new JsonBodyFilter());
                options.Filters.Add(new QueryBindingFailureFilter());
            })
            .ConfigureApiBehaviorOptions(options =>
            {
                options.SuppressMapClientErrors = true;
                options.InvalidModelStateResponseFactory = _ => new StatusCodeResult(StatusCodes.Status400BadRequest);
            });

        services.AddOptions<JsonOptions>().Configure<IOptions<HttpJsonOptions>>((mvc, http) =>
        {
            mvc.JsonSerializerOptions.MaxDepth = JsonMaxDepth;
            mvc.JsonSerializerOptions.Encoder = http.Value.SerializerOptions.Encoder;
        });

        return services;
    }
}
