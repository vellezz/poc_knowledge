using Materials.Application.BuildingBlocks;
using Materials.Application.BuildingBlocks.Security;
using Materials.Application.Editorial;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Languages;
using Materials.Domain.Markup;
using MediatR;

namespace Materials.Application.Features.ContentVersions.CreateVersion;

internal sealed class CreateVersionHandler(
    IContentRepository contents, IContentVersionRepository versions, IReferenceDirectory directory, IMarkupProcessor markup,
    ICurrentUser user, TimeProvider clock, IUnitOfWork unitOfWork)
    : IRequestHandler<CreateVersionCommand, Result<WrittenVersion>>
{
    public async Task<Result<WrittenVersion>> Handle(CreateVersionCommand command, CancellationToken cancellationToken)
    {
        if (!user.RequireEditor().TryGetValue(out var editor, out var noEditor)) return noEditor;
        var content = await contents.GetAsync(ContentId.From(command.ContentId), cancellationToken);
        if (content is null) return ContentErrors.NotFound(command.ContentId);
        if (!LanguageCode.Create(command.Language, "language").TryGetValue(out var languageCode, out var invalidLanguage)) return invalidLanguage;
        if (!await directory.LanguageExistsAsync(languageCode, cancellationToken)) return LanguageErrors.Unknown(languageCode);
        ContentVersion? source = null;
        if (command.FromVersionId is { } sourceId)
        {
            source = await versions.GetAsync(ContentVersionId.From(sourceId), cancellationToken);
            if (source is null) return ContentVersionErrors.UnknownSourceVersion(sourceId);
        }

        var line = await versions.GetLineAsync(content.Id, languageCode, cancellationToken);
        var body = markup.Process(source?.Body.Markdown ?? string.Empty);
        if (!content.StartVersion(languageCode, line, source, body, editor, clock.GetUtcNow()).TryGetValue(out var version, out var failure)) return failure;
        versions.Add(version);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return WrittenVersion.From(version);
    }
}
