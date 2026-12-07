using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;
using Microsoft.OpenApi;

namespace Media.Api.Http;

public sealed record FilePart(Stream Content, string? ContentType, string? FileName);

// The "file" part of a multipart body, read forward straight from the request: the service keeps no copy of the file
// in memory or on disk (containers have no local storage to spare).
public static class MultipartFile
{
    private const string PartName = "file";

    public static async Task<FilePart?> OpenAsync(HttpRequest request, long partLimit, CancellationToken cancellationToken)
    {
        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var type)) return null;
        var boundary = HeaderUtilities.RemoveQuotes(type.Boundary).Value;
        if (string.IsNullOrEmpty(boundary)) return null;

        var reader = new MultipartReader(boundary, request.Body) { BodyLengthLimit = partLimit };
        while (await reader.ReadNextSectionAsync(cancellationToken) is { } section)
        {
            if (!ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var disposition)) continue;
            if (!disposition.IsFileDisposition() || HeaderUtilities.RemoveQuotes(disposition.Name).Value != PartName) continue;
            var fileName = HeaderUtilities.RemoveQuotes(disposition.FileNameStar.HasValue ? disposition.FileNameStar : disposition.FileName).Value;
            return new FilePart(section.Body, section.ContentType, fileName);
        }

        return null;
    }

    // An action that streams the body has no form parameter, so the document is told about the part explicitly.
    public static OpenApiRequestBody OpenApiBody() => new()
    {
        Required = true,
        Content = new Dictionary<string, OpenApiMediaType>
        {
            ["multipart/form-data"] = new()
            {
                Schema = new OpenApiSchema
                {
                    Type = JsonSchemaType.Object,
                    Required = new HashSet<string> { PartName },
                    Properties = new Dictionary<string, IOpenApiSchema>
                    {
                        [PartName] = new OpenApiSchema { Type = JsonSchemaType.String, Format = "binary" },
                    },
                },
            },
        },
    };
}
