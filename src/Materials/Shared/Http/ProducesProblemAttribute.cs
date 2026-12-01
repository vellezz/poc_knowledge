using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Shared.Http;

/// <summary>Deklaracja odpowiedzi błędu akcji w OpenAPI: status z treścią <see cref="ProblemResponse"/> (<c>application/problem+json</c>).</summary>
/// <param name="statusCode">Status HTTP błędu.</param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class ProducesProblemAttribute(int statusCode)
    : ProducesResponseTypeAttribute(typeof(ProblemResponse), statusCode, MediaTypeNames.Application.ProblemJson);
