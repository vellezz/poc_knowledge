using Materials.Application.BuildingBlocks.Pipeline;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Markup;

namespace Materials.Application.Features.ContentVersions.CreateVersion;

/// <summary>
/// Wczytuje żywy materiał, język ze słownika, wersję źródłową i stan linii, przetwarza treść szkicu (pustą albo źródła)
/// i woła <see cref="Content.StartVersion"/>; nowy agregat trafia do repozytorium.
/// </summary>
internal sealed class CreateVersionHandler(
    IContentRepository contents, IContentVersionRepository versions, IReferenceDirectory directory, IMarkupProcessor markup,
    ICurrentUser user, IClock clock)
    : ICommandHandler<CreateVersion, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateVersion command, CancellationToken cancellationToken)
    {
        var content = await contents.GetAsync(ContentId.From(command.ContentId), cancellationToken);
        if (content is null) return ContentErrors.NotFound(command.ContentId);
        var language = string.IsNullOrWhiteSpace(command.Language) ? null : await directory.FindLanguageAsync(command.Language, cancellationToken);
        if (language is not { } languageCode) return ContentVersionErrors.UnknownLanguage(command.Language);
        var source = command.FromVersionId is { } sourceId ? await versions.GetAsync(ContentVersionId.From(sourceId), cancellationToken) : null;
        if (command.FromVersionId is { } requestedSource && source is null) return ContentVersionErrors.UnknownSourceVersion(requestedSource);
        var line = await versions.GetLineAsync(content.Id, languageCode, cancellationToken);
        var body = markup.Process(source?.Body.Markdown ?? string.Empty);
        if (!content.StartVersion(languageCode, line, source, body, user.AsEditor(), clock.UtcNow).TryGetValue(out var version, out var failure)) return failure;
        versions.Add(version);
        return version.Id.Value;
    }
}
