using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using MediatR;

namespace Materials.Application.Features.Library.MyLibrary.GetMyHistory;

public sealed record GetMyHistoryQuery(ExperienceCode? Experience, LanguageCode? Language, string? Status, string? Cursor, int? Limit) : IRequest<Result<MyContentPage>>;
