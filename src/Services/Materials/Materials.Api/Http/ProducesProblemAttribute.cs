using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Http;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class ProducesProblemAttribute(int statusCode)
    : ProducesResponseTypeAttribute(typeof(ProblemResponse), statusCode, MediaTypeNames.Application.ProblemJson);
