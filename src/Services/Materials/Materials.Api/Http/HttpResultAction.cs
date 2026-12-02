using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Http;

public sealed class HttpResultAction(IResult result) : IActionResult
{
    public Task ExecuteResultAsync(ActionContext context) => result.ExecuteAsync(context.HttpContext);
}
