using FluentValidation;
using FluentValidation.Results;
using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.BuildingBlocks.Pipeline;

/// <summary>
/// Trzecie zachowanie potoku: walidatory FluentValidation sprawdzają kształt wejścia (wymagane pola, długości, formaty,
/// limity list). Wszystkie błędy trafiają do jednej porażki 422 <c>validation_failed</c> z listą <c>errors</c>: kod błędu
/// walidatora (<c>WithErrorCode</c>), ścieżka pola w notacji kontraktu (<c>followUps[0].code</c>) i opis. Reguły biznesowe
/// zostają w agregacie.
/// </summary>
internal sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : IResultFactory<TResponse>
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var failures = new List<ValidationFailure>();
        foreach (var validator in validators)
        {
            var result = await validator.ValidateAsync(request, cancellationToken);
            failures.AddRange(result.Errors);
        }

        if (failures.Count == 0)
        {
            return await next(cancellationToken);
        }

        return TResponse.FromFailure(Failure.Validation(
            [.. failures.Select(failure => ValidationError.ForField(ContractFieldPath(failure.PropertyName), failure.ErrorCode, failure.ErrorMessage))]));
    }

    /// <summary>
    /// Ścieżka pola w notacji kontraktu JSON: każdy człon małą literą (<c>FollowUps[0].Code</c> → <c>followUps[0].code</c>).
    /// Pola ciała żądania zagnieżdżonego w komendzie walidatory nazywają jawnie (<c>OverridePropertyName</c>).
    /// </summary>
    private static string ContractFieldPath(string propertyName)
        => string.Join('.', propertyName.Split('.')
            .Select(segment => segment.Length == 0 ? segment : char.ToLowerInvariant(segment[0]) + segment[1..]));
}
