using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

public sealed record PutSubtitlesCommand(string Code, string Language, Stream Content, string? ContentType) : IRequest<Result>;

public sealed record DeleteSubtitlesCommand(string Code, string Language) : IRequest<Result>;

internal sealed class PutSubtitlesHandler(IMediaFileRepository files, IMediaStorage storage) : IRequestHandler<PutSubtitlesCommand, Result>
{
    private const string WebVtt = "text/vtt";

    public async Task<Result> Handle(PutSubtitlesCommand command, CancellationToken cancellationToken)
    {
        if (!LanguageCode.Create(command.Language).TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        if (await files.FindByTextAsync(command.Code, cancellationToken) is not { } file) return MediaErrors.NotFound(command.Code);
        if (command.ContentType?.Split(';')[0].Trim().ToLowerInvariant() != WebVtt) return MediaErrors.SubtitlesNotWebVtt(command.ContentType);

        // Subtitles are small (2 MB at most), so they are read into memory to learn their size before anything is stored.
        using var subtitles = new MemoryStream();
        var content = new SizeLimitedStream(command.Content, MediaLimits.SubtitlesMaxBytes);
        try
        {
            await content.CopyToAsync(subtitles, cancellationToken);
        }
        catch when (content.Exceeded)
        {
            return MediaErrors.SubtitlesTooLarge();
        }

        if (file.SetSubtitles(language, subtitles.Length).TryGetFailure(out var invalid)) return invalid;

        // Replaced subtitles keep their key, so a new upload replaces the object; a row that is not saved leaves the previous row valid.
        subtitles.Position = 0;
        await storage.UploadAsync(file.SubtitlesKey(language)!, subtitles, WebVtt, cancellationToken);
        return await files.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class DeleteSubtitlesHandler(IMediaFileRepository files, IMediaStorage storage) : IRequestHandler<DeleteSubtitlesCommand, Result>
{
    public async Task<Result> Handle(DeleteSubtitlesCommand command, CancellationToken cancellationToken)
    {
        if (!LanguageCode.Create(command.Language).TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        if (await files.FindByTextAsync(command.Code, cancellationToken) is not { } file) return MediaErrors.NotFound(command.Code);
        var subtitles = file.SubtitlesKey(language);
        if (file.RemoveSubtitles(language).TryGetFailure(out var notFound)) return notFound;
        if ((await files.SaveChangesAsync(cancellationToken)).TryGetFailure(out var conflict)) return conflict;
        await storage.DeleteAsync(subtitles!, cancellationToken);
        return Result.Success();
    }
}
