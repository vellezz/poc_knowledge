using Media.Application.Ports;
using Media.Domain;
using Media.Domain.BuildingBlocks;
using MediatR;

namespace Media.Application.Features;

public sealed record ListMediaLabelsQuery : IRequest<Result<IReadOnlyList<MediaLabelCount>>>;

/// <summary>Adds labels to every named file and takes others away, all or nothing.</summary>
public sealed record ChangeMediaLabelsCommand(IReadOnlyList<string>? Codes, IReadOnlyList<string>? Add, IReadOnlyList<string>? Remove) : IRequest<Result>;

internal sealed class ListMediaLabelsHandler(IMediaFileRepository files) : IRequestHandler<ListMediaLabelsQuery, Result<IReadOnlyList<MediaLabelCount>>>
{
    public async Task<Result<IReadOnlyList<MediaLabelCount>>> Handle(ListMediaLabelsQuery query, CancellationToken cancellationToken)
    {
        return Result<IReadOnlyList<MediaLabelCount>>.Success(await files.LabelsAsync(cancellationToken));
    }
}

internal sealed class ChangeMediaLabelsHandler(IMediaFileRepository files) : IRequestHandler<ChangeMediaLabelsCommand, Result>
{
    public async Task<Result> Handle(ChangeMediaLabelsCommand command, CancellationToken cancellationToken)
    {
        if (!MediaCodeList.Create(command.Codes).TryGetValue(out var codes, out var invalidCodes)) return invalidCodes;
        if (!Labels(command.Add).TryGetValue(out var add, out var invalidAdd)) return invalidAdd;
        if (!Labels(command.Remove).TryGetValue(out var remove, out var invalidRemove)) return invalidRemove;

        var found = await files.FindManyToChangeAsync(codes.WellFormed, cancellationToken);
        if (codes.MissingFrom(found) is [var missing, ..]) return MediaErrors.NotFound(missing);
        foreach (var file in found)
        {
            if (file.ChangeLabels(add, remove).TryGetFailure(out var tooMany)) return tooMany;
        }

        return await files.SaveChangesAsync(cancellationToken);
    }

    private static Result<IReadOnlyCollection<MediaLabel>> Labels(IReadOnlyList<string>? names)
    {
        HashSet<MediaLabel> labels = [];
        foreach (var name in names ?? [])
        {
            if (!MediaLabel.Create(name).TryGetValue(out var label, out var invalid)) return invalid;
            labels.Add(label);
        }

        return labels;
    }
}
