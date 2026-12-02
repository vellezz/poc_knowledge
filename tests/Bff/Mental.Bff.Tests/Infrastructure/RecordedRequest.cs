namespace Mental.Bff.Tests.Infrastructure;

/// <summary>Żądanie BFF-a do serwisu zapamiętane przez <see cref="StubDownstream"/>.</summary>
public sealed record RecordedRequest(HttpMethod Method, Uri Uri, string? Authorization, string? IfMatch, string? Body);
