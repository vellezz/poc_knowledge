using Microsoft.AspNetCore.Http.Features;

namespace Materials.Api.Http;

public static class BodySizeLimits
{
    public static IApplicationBuilder UseBodySizeLimits(this IApplicationBuilder app)
        => app.Use(async (context, next) =>
        {
            if (context.GetEndpoint()?.Metadata.GetMetadata<BodySizeLimitAttribute>() is { } limit)
            {
                if (context.Request.ContentLength > limit.MaxBytes)
                {
                    await ApiProblems.Problem(StatusCodes.Status413PayloadTooLarge, ApiProblems.PayloadTooLarge,
                        $"Ciało żądania może mieć najwyżej {limit.MaxBytes} bajtów.").ExecuteAsync(context);
                    return;
                }

                if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } feature)
                {
                    feature.MaxRequestBodySize = limit.MaxBytes;
                }
            }

            await next(context);
        });
}
