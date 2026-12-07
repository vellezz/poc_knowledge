using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

public sealed record PutMediaTextsCommand(string Code, string Language, string? Alt, string? Caption, string? Transcript) : IRequest<Result>;

public sealed record DeleteMediaTextsCommand(string Code, string Language) : IRequest<Result>;

internal sealed class PutMediaTextsHandler(IMediaFileRepository files) : IRequestHandler<PutMediaTextsCommand, Result>
{
    public async Task<Result> Handle(PutMediaTextsCommand command, CancellationToken cancellationToken)
    {
        if (!LanguageCode.Create(command.Language).TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        if (await files.FindByTextAsync(command.Code, cancellationToken) is not { } file) return MediaErrors.NotFound(command.Code);
        if (file.SetTexts(language, command.Alt, command.Caption, command.Transcript).TryGetFailure(out var invalid)) return invalid;
        return await files.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class DeleteMediaTextsHandler(IMediaFileRepository files, IMediaStorage storage) : IRequestHandler<DeleteMediaTextsCommand, Result>
{
    public async Task<Result> Handle(DeleteMediaTextsCommand command, CancellationToken cancellationToken)
    {
        if (!LanguageCode.Create(command.Language).TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        if (await files.FindByTextAsync(command.Code, cancellationToken) is not { } file) return MediaErrors.NotFound(command.Code);
        var subtitles = file.Texts.FirstOrDefault(t => t.Language == language)?.SubtitlesStorageKey;
        if (file.RemoveTexts(language).TryGetFailure(out var notFound)) return notFound;
        if ((await files.SaveChangesAsync(cancellationToken)).TryGetFailure(out var conflict)) return conflict;
        if (subtitles is not null) await storage.DeleteAsync(subtitles, cancellationToken);
        return Result.Success();
    }
}
