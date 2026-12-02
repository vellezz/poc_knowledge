using System.ComponentModel.DataAnnotations;

namespace Bff.Common.Downstream;

public sealed class DownstreamOptions : IValidatableObject
{
    public string? BaseAddress { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Uri.TryCreate(BaseAddress, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            yield return new ValidationResult(
                $"'BaseAddress' serwisu musi być bezwzględnym adresem http albo https (jest: '{BaseAddress}').", [nameof(BaseAddress)]);
        }
    }
}
