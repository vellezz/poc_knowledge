using FluentValidation;
using Materials.Domain.Library.Ratings;

namespace Materials.Application.Features.Library.Ratings.RateContent;

internal sealed class RateContentValidator : AbstractValidator<RateContentCommand>
{
    public RateContentValidator() => RuleFor(c => c.Rating).InclusiveBetween(ContentRating.MinRating, ContentRating.MaxRating);
}
