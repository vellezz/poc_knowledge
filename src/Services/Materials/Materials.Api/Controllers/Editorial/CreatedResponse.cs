namespace Materials.Api.Controllers.Editorial;

/// <summary>Odpowiedź 201 utworzenia materiału albo kursu (adres w nagłówku <c>Location</c>).</summary>
/// <param name="Id">Identyfikator utworzonego zasobu.</param>
public sealed record CreatedResponse(Guid Id);
