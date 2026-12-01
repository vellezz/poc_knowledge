using Materials.Catalog.Domain.Common;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.Workflow;
using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.ContentVersions;

/// <summary>
/// Publikacja wersji materiału — reguła, która wychodzi poza jeden agregat:
/// <list type="bullet">
/// <item>publikować można tylko wersję żywego materiału, a materiał nie może zostać usunięty w trakcie publikacji;</item>
/// <item>wszystko, na co wersja wskazuje, musi istnieć w chwili publikacji (<see cref="BrokenReferences"/>);</item>
/// <item>w linii języka opublikowana jest najwyżej jedna wersja: poprzednią zdejmuje nowa publikacja.</item>
/// </list>
/// O samej wersji (stan, uprawnienie, blokady) rozstrzyga <see cref="ContentVersion.Publish"/>.
/// </summary>
public sealed class ContentPublication(IContentRepository contents, IContentVersionRepository versions, IReferenceDirectory directory)
{
    public async Task<Result<Done>> PublishAsync(
        ContentVersion version, EditorialActor publisher, string? comment, DateTimeOffset now, CancellationToken ct)
    {
        var content = await contents.GetAsync(version.ContentId, ct);
        if (content is null)
        {
            return ContentVersion.NotFound(version.Id);
        }

        var previous = await versions.FindPublishedAsync(version.ContentId, version.Language, ct);
        var brokenReferences = await BrokenReferences.FindAsync(version, directory, ct);

        var published = version.Publish(content, publisher, comment, brokenReferences, now);
        if (!published.IsSuccess)
        {
            return published;
        }

        // Odczyt linii mógł zobaczyć samą publikowaną wersję — opublikowaną przed chwilą przez kogoś innego. Nie ma wtedy kogo
        // zastępować, a zapis i tak się nie powiedzie, bo wersja zmieniła się od odczytu.
        if (previous is not null && previous.Id != version.Id)
        {
            previous.SupersededBy(version, publisher, now);
        }

        // Publikacja i usunięcie materiału wykluczają się: zapis publikacji przejdzie tylko wtedy, gdy materiał nie zmienił się
        // od odczytu, a usunięcie rozpoczęte w tym samym czasie zobaczy już opublikowaną wersję i ją zdejmie.
        contents.RequireUnchangedOnSave(content);
        return Done.Value;
    }
}
