namespace Fizjo.Bff.Tests.Infrastructure;

public sealed record RecordedRequest(HttpMethod Method, Uri Uri, string? Authorization, string? Body);
