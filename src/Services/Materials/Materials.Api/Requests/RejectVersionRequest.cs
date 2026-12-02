using System.ComponentModel.DataAnnotations;

namespace Materials.Api.Requests;

/// <summary>Ciało odrzucenia wersji w recenzji.</summary>
/// <param name="Comment">Uwaga recenzji dla autora (wymagana, do 2000 znaków); trafia też do dziennika obiegu.</param>
public sealed record RejectVersionRequest([property: Required] string? Comment);
