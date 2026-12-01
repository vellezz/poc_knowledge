using Microsoft.AspNetCore.Http.Features;

namespace Materials.Shared.Http;

public static class BodySizeLimits
{
    /// <summary>
    /// Egzekwuje <see cref="BodySizeLimitAttribute"/> przed wiązaniem ciała: zadeklarowany <c>Content-Length</c> ponad
    /// limit to od razu 413 (problem <c>payload_too_large</c>); dla ciała bez długości limit przejmuje serwer
    /// (<see cref="IHttpMaxRequestBodySizeFeature"/>), a przekroczenie kończy się 413 przy odczycie.
    /// </summary>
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
