namespace Mental.Bff;

public sealed class MaterialsServiceOptions
{
    public string? BaseAddress { get; set; }

    public bool HasValidBaseAddress
        => Uri.TryCreate(BaseAddress, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
