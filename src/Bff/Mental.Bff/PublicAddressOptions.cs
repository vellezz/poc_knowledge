namespace Mental.Bff;

public sealed class PublicAddressOptions
{
    /// <summary>The address under which clients see this BFF; without it the host of the request is used.</summary>
    public Uri? PublicBaseUrl { get; set; }
}
