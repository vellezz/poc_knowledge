namespace Bff.Tests;

public sealed record RecordedRequest(HttpMethod Method, Uri Uri, string? Authorization, string? IfMatch, string? Body);
