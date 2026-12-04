using Materials.Domain.BuildingBlocks;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyContinue;

public sealed record GetMyContinueQuery(string? Experience, string? Language, int? Limit) : IRequest<Result<ItemList<MyContentItem>>>;
