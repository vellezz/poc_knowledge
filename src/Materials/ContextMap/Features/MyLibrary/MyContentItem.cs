using Materials.Activity.Application.Reading;
using Materials.Catalog.Application.Features.Reading;

namespace Materials.ContextMap.Features.MyLibrary;

/// <summary>Pozycja list „moje”: streszczenie materiału (widocznego dla żądania) i stan użytkownika.</summary>
public sealed record MyContentItem(ContentSummary Content, ContentStateDto State);
