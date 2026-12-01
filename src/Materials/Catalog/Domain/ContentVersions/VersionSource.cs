using Materials.Catalog.Domain.Contents;
namespace Materials.Catalog.Domain.ContentVersions;

/// <summary>Pozycja bibliografii wersji materiału, na pozycji <see cref="Order"/>.</summary>
public sealed class VersionSource
{
    private VersionSource()
    {
        Code = string.Empty;
        Text = string.Empty;
    }

    internal VersionSource(SourceEntry entry, int order)
    {
        Code = entry.Code;
        Order = order;
        Text = entry.Text;
        Url = entry.Url;
        Doi = entry.Doi;
    }

    public string Code { get; private set; }

    public int Order { get; private set; }

    public string Text { get; private set; }

    public string? Url { get; private set; }

    public string? Doi { get; private set; }
}
