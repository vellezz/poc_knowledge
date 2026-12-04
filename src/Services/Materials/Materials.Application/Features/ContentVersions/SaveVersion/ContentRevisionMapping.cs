using Materials.Domain.BuildingBlocks;
using Materials.Domain.ContentVersions;

namespace Materials.Application.Features.ContentVersions.SaveVersion;

internal static class ContentRevisionMapping
{
    public static Result<ContentRevision> ToRevision(this SaveVersionInput input)
        => ContentRevision.Create(new ContentRevisionInput(
            input.Title, input.Summary, input.DurationSec, input.Level, input.AgeBand, input.ReviewDueAt, input.IsMajorChange,
            input.CompletionPercent, input.CompletionMinSec, input.MinAppVersion, input.AllowOffline, input.OfflineSizeBytes,
            input.Experiences, input.Tags,
            input.Persons?.Select(p => new PersonCreditInput(p?.PersonCode, p?.Role)).ToList(),
            input.Sources?.Select(s => new SourceInput(s?.Code, s?.Text, s?.Url, s?.Doi)).ToList(),
            input.FollowUps?.Select(f => new FollowUpInput(f?.Kind, f?.Code, f?.Label, f?.Role, f is { RequiredForCompletion: true })).ToList(),
            input.RequiredQuizCodes));
}
