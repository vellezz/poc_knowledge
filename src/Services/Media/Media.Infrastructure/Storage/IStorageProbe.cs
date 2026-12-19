namespace Media.Infrastructure.Storage;

/// <summary>Tells whether the storage answers; it never creates anything (the deployment owns the bucket, container or share).</summary>
public interface IStorageProbe
{
    Task ProbeAsync(CancellationToken ct);
}
