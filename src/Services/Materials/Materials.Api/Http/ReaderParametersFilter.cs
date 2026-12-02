using Materials.Application.BuildingBlocks.RequestCodes;
using MediatR;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Materials.Api.Http;

/// <summary>
/// Globalny filtr akcji: akcja z parametrem <see cref="ReaderParameters"/> albo <see cref="ExperienceParameter"/> dostaje
/// handler dopiero po sprawdzeniu experience (i języka, gdy wymagany) ze słownikami — inaczej 400
/// <c>invalid_experience</c> / <c>invalid_language</c>. Działa po filtrze użytkownika aktywności (401), przed błędem
/// innego parametru zapytania lub trasy (<see cref="QueryBindingFailureFilter"/>) i przed <c>If-Match</c>.
/// </summary>
public sealed class ReaderParametersFilter : IAsyncActionFilter, IOrderedFilter
{
    public int Order => FilterOrder.ReaderParameters;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var parameters = context.ActionDescriptor.Parameters;
        var reader = parameters.FirstOrDefault(p => p.ParameterType == typeof(ReaderParameters));
        var experienceOnly = parameters.FirstOrDefault(p => p.ParameterType == typeof(ExperienceParameter));
        if (reader is null && experienceOnly is null)
        {
            await next();
            return;
        }

        CheckRequestCodes request;
        if (reader is not null)
        {
            var values = Argument<ReaderParameters>(context, reader.Name);
            request = new CheckRequestCodes(values?.Experience, values?.Language, LanguageRequired: true);
        }
        else
        {
            var values = Argument<ExperienceParameter>(context, experienceOnly!.Name);
            request = new CheckRequestCodes(values?.Experience, null, LanguageRequired: false);
        }

        var sender = context.HttpContext.RequestServices.GetRequiredService<ISender>();
        var result = await sender.Send(request, context.HttpContext.RequestAborted);
        if (!result.IsSuccess)
        {
            context.Result = new HttpResultAction(ApiProblems.From(result.Failure!));
            return;
        }

        await next();
    }

    private static T? Argument<T>(ActionExecutingContext context, string name) where T : class
        => context.ActionArguments.TryGetValue(name, out var value) ? value as T : null;

}
