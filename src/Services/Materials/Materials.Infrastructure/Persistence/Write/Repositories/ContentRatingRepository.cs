using Materials.Domain.Library.Common;
using Materials.Domain.Library.Ratings;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Write.Repositories;

internal sealed class ContentRatingRepository(MaterialsWriteDbContext db) : IContentRatingRepository
{
    public Task<ContentRating?> FindAsync(UserId userId, Guid contentId, CancellationToken ct)
        => db.ContentRatings.SingleOrDefaultAsync(r => r.UserId == userId && r.ContentId == contentId, ct);

    public void Add(ContentRating rating) => db.ContentRatings.Add(rating);
}
