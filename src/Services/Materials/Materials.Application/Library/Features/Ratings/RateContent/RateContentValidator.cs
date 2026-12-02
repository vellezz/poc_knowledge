using FluentValidation;
using Materials.Domain.Library.Ratings;

namespace Materials.Application.Library.Features.Ratings.RateContent;

/// <summary>Ocena to liczba całkowita 1–5.</summary>
internal sealed class RateContentValidator : AbstractValidator<RateContent>
{
    public RateContentValidator() => RuleFor(c => c.Rating).InclusiveBetween(ContentRating.MinRating, ContentRating.MaxRating);
}
