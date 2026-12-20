using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

public sealed record SetMediaRightsCommand(string Code, string? Author, string? Source, string? License, DateOnly? RightsExpireOn) : IRequest<Result>;

/// <summary>Both numbers, or neither to take the point away.</summary>
public sealed record SetMediaFocalPointCommand(string Code, double? X, double? Y) : IRequest<Result>;

internal sealed class SetMediaRightsHandler(IMediaFileRepository files) : IRequestHandler<SetMediaRightsCommand, Result>
{
    public async Task<Result> Handle(SetMediaRightsCommand command, CancellationToken cancellationToken)
    {
        if (await files.FindByTextAsync(command.Code, cancellationToken) is not { } file) return MediaErrors.NotFound(command.Code);
        if (file.SetRights(command.Author, command.Source, command.License, command.RightsExpireOn).TryGetFailure(out var invalid)) return invalid;
        return await files.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class SetMediaFocalPointHandler(IMediaFileRepository files) : IRequestHandler<SetMediaFocalPointCommand, Result>
{
    public async Task<Result> Handle(SetMediaFocalPointCommand command, CancellationToken cancellationToken)
    {
        if (await files.FindByTextAsync(command.Code, cancellationToken) is not { } file) return MediaErrors.NotFound(command.Code);
        FocalPoint? point = null;
        if (command.X is not null || command.Y is not null)
        {
            if (!FocalPoint.Create(command.X ?? -1, command.Y ?? -1).TryGetValue(out var given, out var invalidPoint)) return invalidPoint;
            point = given;
        }

        if (file.SetFocalPoint(point).TryGetFailure(out var invalid)) return invalid;
        return await files.SaveChangesAsync(cancellationToken);
    }
}
