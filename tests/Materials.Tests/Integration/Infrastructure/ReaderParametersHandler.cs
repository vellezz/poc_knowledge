namespace Materials.Tests.Integration.Infrastructure;

/// <summary>
/// Dopisuje do żądań czytelnika (<c>/v1/catalog/…</c>, <c>/v1/me/…</c>) parametry <c>experience</c> i <c>language</c>
/// tożsamości testowej — tak jak zrobi to BFF. Parametr podany już w adresie (także pusty) zostaje bez zmian; zapis
/// zdarzeń (<c>POST /v1/me/events</c>) dostaje samo <c>experience</c>. Wartość <c>null</c> w tożsamości: bez parametru.
/// </summary>
internal sealed class ReaderParametersHandler(string? experience, string? language) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri is { } uri && IsReaderPath(uri.AbsolutePath))
        {
            var query = uri.Query.TrimStart('?');
            var keys = query.Split('&', StringSplitOptions.RemoveEmptyEntries).Select(p => Uri.UnescapeDataString(p.Split('=')[0])).ToHashSet();
            var added = new List<string>();
            if (experience is not null && !keys.Contains(Routes.Parameters.Experience))
                added.Add($"{Routes.Parameters.Experience}={Uri.EscapeDataString(experience)}");
            if (language is not null && !keys.Contains(Routes.Parameters.Language) && !IsEventWrite(request.Method, uri.AbsolutePath))
                added.Add($"{Routes.Parameters.Language}={Uri.EscapeDataString(language)}");

            if (added.Count > 0)
            {
                var builder = new UriBuilder(uri) { Query = string.Join('&', query.Length == 0 ? added : [query, .. added]) };
                request.RequestUri = builder.Uri;
            }
        }

        return base.SendAsync(request, cancellationToken);
    }

    private static bool IsReaderPath(string path)
        => path.StartsWith(Routes.Catalog.Root + "/", StringComparison.Ordinal) || path == Routes.Catalog.Root
           || path.StartsWith(Routes.Me.Root + "/", StringComparison.Ordinal) || path == Routes.Me.Root;

    private static bool IsEventWrite(HttpMethod method, string path) => method == HttpMethod.Post && path == Routes.Me.Events;
}
