using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace Materials.Shared.Http;

/// <summary>
/// Rejestracja kontrolerów MVC z jednym kontraktem błędu (<see cref="ApiProblems"/>). Wiązanie żądania działa jak
/// dotąd: nieczytelne ciało albo parametr to 400 <c>bad_request</c> (<c>problem+json</c> bez szczegółów), zły typ treści
/// to 415 <c>unsupported_media_type</c>, pusty parametr zapytania zostaje pustym tekstem, a o poprawności treści
/// rozstrzyga aplikacja (422 z <c>errors</c>) — MVC niczego nie waliduje sam i nie wymaga pól z typów nienullowalnych.
/// </summary>
public static class ApiControllers
{
    public static IServiceCollection AddApiControllers(this IServiceCollection services)
    {
        services.AddControllers(options =>
            {
                options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
                options.ModelValidatorProviders.Clear();
                options.ModelMetadataDetailsProviders.Add(new KeepEmptyStrings());
            })
            .ConfigureApiBehaviorOptions(options =>
            {
                // Odpowiedzi 4xx bez treści (np. 415) uzupełnia middleware stron statusu, jak każdą inną.
                options.SuppressMapClientErrors = true;
                options.InvalidModelStateResponseFactory = _ => new HttpResultAction(
                    ApiProblems.Problem(StatusCodes.Status400BadRequest, ApiProblems.BadRequest, null));
            });

        return services;
    }

    /// <summary><c>?q=</c> wiąże się jako pusty tekst, nie <c>null</c> — rozróżnienie należy do przypadku użycia.</summary>
    private sealed class KeepEmptyStrings : IDisplayMetadataProvider
    {
        public void CreateDisplayMetadata(DisplayMetadataProviderContext context)
            => context.DisplayMetadata.ConvertEmptyStringToNull = false;
    }
}
