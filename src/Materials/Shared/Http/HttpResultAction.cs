using Microsoft.AspNetCore.Mvc;

namespace Materials.Shared.Http;

/// <summary>
/// Odpowiedź <see cref="IResult"/> w potoku MVC (filtr, który kończy żądanie, albo odpowiedź na błąd wiązania):
/// wykonuje ją ta sama implementacja co w akcjach, więc kształt problemu jest wszędzie jeden.
/// </summary>
public sealed class HttpResultAction(IResult result) : IActionResult
{
    public Task ExecuteResultAsync(ActionContext context) => result.ExecuteAsync(context.HttpContext);
}
