using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

public sealed record PutSubtitlesCommand(string Code, string Language, Stream Content, string? ContentType, long SizeBytes) : IRequest<Result>;

public sealed record DeleteSubtitlesCommand(string Code, string Language) : IRequest<Result>;

internal sealed class PutSubtitlesHandler(IMediaFileRepository files, IMediaStorage storage) : IRequestHandler<PutSubtitlesCommand, Result>
{
    private const string WebVtt = "text/vtt";

    public async Task<Result> Handle(PutSubtitlesCommand command, CancellationToken cancellationToken)
    {
        if (!LanguageCode.Create(command.Language).TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        if (await files.FindByTextAsync(command.Code, cancellationToken) is not { } file) return MediaErrors.NotFound(command.Code);
        if (command.ContentType?.Split(';')[0].Trim().ToLowerInvariant() != WebVtt) return MediaErrors.SubtitlesNotWebVtt(command.ContentType);
        if (file.SetSubtitles(language, command.SizeBytes).TryGetFailure(out var invalid)) return invalid;

        // The key of a language is fixed, so a new upload replaces the object; a row that is not saved leaves the previous row valid.
        await storage.UploadAsync(MediaFile.SubtitlesKey(file.Code, language), command.Content, WebVtt, cancellationToken);
        return await files.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class DeleteSubtitlesHandler(IMediaFileRepository files, IMediaStorage storage) : IRequestHandler<DeleteSubtitlesCommand, Result>
{
    public async Task<Result> Handle(DeleteSubtitlesCommand command, CancellationToken cancellationToken)
    {
        if (!LanguageCode.Create(command.Language).TryGetValue(out var language, out var invalidLanguage)) return invalidLanguage;
        if (await files.FindByTextAsync(command.Code, cancellationToken) is not { } file) return MediaErrors.NotFound(command.Code);
        if (file.RemoveSubtitles(language).TryGetFailure(out var notFound)) return notFound;
        if ((await files.SaveChangesAsync(cancellationToken)).TryGetFailure(out var conflict)) return conflict;
        await storage.DeleteAsync(MediaFile.SubtitlesKey(file.Code, language), cancellationToken);
        return Result.Success();
    }
}
