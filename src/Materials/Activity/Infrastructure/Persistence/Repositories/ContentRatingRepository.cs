using Materials.Activity.Domain.Ratings;
using Microsoft.EntityFrameworkCore;

namespace Materials.Activity.Infrastructure.Persistence.Repositories;

internal sealed class ContentRatingRepository(ActivityWriteDbContext db) : IContentRatingRepository
{
    public Task<bool> ApplyLatestAsync(ContentRating rating, CancellationToken ct)
    {
        db.Enlist(rating);
        var userId = rating.UserId;
        var contentId = rating.ContentId;
        var value = rating.Rating;
        var at = rating.At;
        var row = db.ContentRatings.Where(r => r.UserId == userId && r.ContentId == contentId);

        return LatestWinsWrite.ApplyAsync(
            () => row.Where(r => r.At <= at).ExecuteUpdateAsync(s => s.SetProperty(r => r.Rating, value).SetProperty(r => r.At, at), ct),
            () => row.AnyAsync(ct),
            () => db.ContentRatings.Add(rating));
    }
}
