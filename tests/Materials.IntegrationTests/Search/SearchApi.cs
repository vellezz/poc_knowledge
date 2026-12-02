using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Materials.Application.Features.ContentVersions.SaveVersion;
using Materials.IntegrationTests.Infrastructure;
using static Materials.IntegrationTests.Catalog.AdminApi;

namespace Materials.IntegrationTests.Search;

/// <summary>Pomocnicze wywołania wyszukiwania i wgląd w indeks Meilisearch wprost (z pominięciem aplikacji).</summary>
internal static class SearchApi
{
    public static async Task<JsonElement> SearchOkAsync(this HttpClient reader, string q, string? extra = null)
    {
        var url = $"{Routes.Catalog.Search}?q={Uri.EscapeDataString(q)}" + (extra is null ? string.Empty : "&" + extra);
        var response = await reader.GetAsync(url, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, text);
        return JsonDocument.Parse(text).RootElement;
    }

    /// <summary>Slugi wyników wyszukiwania w kolejności trafności.</summary>
    public static async Task<List<string>> SearchSlugsAsync(this HttpClient reader, string q, string? extra = null)
        => [.. (await reader.SearchOkAsync(q, extra)).GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("content").GetProperty("slug").GetString()!)];

    public static async Task<List<JsonElement>> SuggestOkAsync(this HttpClient reader, string q)
    {
        var response = await reader.GetAsync($"{Routes.Catalog.Suggest}?q={Uri.EscapeDataString(q)}", Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK, text);
        return [.. JsonDocument.Parse(text).RootElement.EnumerateArray()];
    }

    /// <summary>Komenda publikowalna z treścią, tytułem i opcjonalnymi metadanymi filtrów.</summary>
    public static SaveVersionCommand Body(string title, string body, string[]? experiences = null, string[]? tags = null,
        string? level = null, string? ageBand = null)
        => Command(body, title) with
        {
            Experiences = experiences ?? ["mental"], CompletionPercent = 100, Tags = tags ?? [], Level = level, AgeBand = ageBand,
        };

    /// <summary>Klient HTTP API Meilisearch z kluczem głównym (tylko do sprawdzania i psucia stanu indeksu w testach).</summary>
    public static HttpClient Engine(this MaterialsAppFixture fixture)
    {
        var client = new HttpClient { BaseAddress = new Uri(fixture.MeilisearchUrl) };
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", MaterialsAppFixture.MeilisearchKey);
        return client;
    }

    /// <summary>Dokument z indeksu języka albo <c>null</c>, gdy go nie ma.</summary>
    public static async Task<JsonElement?> EngineDocumentAsync(this MaterialsAppFixture fixture, string language, Guid contentId)
    {
        using var engine = fixture.Engine();
        var response = await engine.GetAsync($"/indexes/{fixture.IndexPrefix}{language}/documents/{contentId}", Ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement.Clone();
    }

    /// <summary>Ustawienia indeksu języka.</summary>
    public static async Task<JsonElement> EngineSettingsAsync(this MaterialsAppFixture fixture, string language)
    {
        using var engine = fixture.Engine();
        var response = await engine.GetAsync($"/indexes/{fixture.IndexPrefix}{language}/settings", Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement.Clone();
    }

    /// <summary>Wysyła żądanie zmieniające stan silnika i czeka na zakończenie jego zadania.</summary>
    public static async Task EngineChangeAsync(this MaterialsAppFixture fixture, HttpMethod method, string path, string? json = null)
    {
        using var engine = fixture.Engine();
        using var request = new HttpRequestMessage(method, path);
        if (json is not null)
            request.Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        var response = await engine.SendAsync(request, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().Be(HttpStatusCode.Accepted, text);
        var taskUid = JsonDocument.Parse(text).RootElement.GetProperty("taskUid").GetInt32();

        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (true)
        {
            var task = JsonDocument.Parse(await engine.GetStringAsync($"/tasks/{taskUid}", Ct)).RootElement;
            var status = task.GetProperty("status").GetString();
            if (status is "succeeded")
                return;
            status.Should().BeOneOf(["enqueued", "processing"], task.ToString());
            DateTime.UtcNow.Should().BeBefore(deadline, "zadanie silnika powinno się zakończyć");
            await Task.Delay(20, Ct);
        }
    }
}
