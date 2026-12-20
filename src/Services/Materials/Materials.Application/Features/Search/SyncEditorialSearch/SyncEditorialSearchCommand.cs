using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Search.SyncEditorialSearch;

/// <summary>Sends the versions changed after the given marks to the index of the panel, at most <paramref name="AtMost"/> of each kind.</summary>
public sealed record SyncEditorialSearchCommand(long ContentsAfter, long CoursesAfter, int AtMost) : IRequest<Result<EditorialSearchSync>>;

/// <summary>How far the index got: the marks to start the next round from.</summary>
public sealed record EditorialSearchSync(long ContentsUpTo, long CoursesUpTo, int Indexed);
