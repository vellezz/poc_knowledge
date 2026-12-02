using Materials.Application.Features.Reading;
using Materials.Application.Library.Reading;

namespace Materials.Application.ContextMap.Features.MyLibrary;

/// <summary>Pozycja list „moje”: streszczenie materiału (widocznego dla żądania) i stan użytkownika.</summary>
public sealed record MyContentItem(ContentSummary Content, ContentStateDto State);
