using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Courses.CountCourses;

/// <summary>The filters are those of the list; without them everything is counted.</summary>
public sealed record CountCoursesQuery(string? Language = null, string? Experience = null, string? Q = null, bool? Mine = null) : IRequest<Result<CourseCounts>>;

/// <summary>How many courses each view of the list has.</summary>
public sealed record CourseCounts(int All, int Todo, int Draft, int InReview, int Approved, int Published, int Withdrawn)
{
    /// <summary>Ile kursów jest w koszu.</summary>
    public int Deleted { get; init; }
}
