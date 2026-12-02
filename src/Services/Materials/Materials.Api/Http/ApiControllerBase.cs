using Materials.Domain.BuildingBlocks;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Api.Http;

[ApiController]
[ProducesProblem(StatusCodes.Status400BadRequest)]
[ProducesProblem(StatusCodes.Status401Unauthorized)]
[ProducesProblem(StatusCodes.Status403Forbidden)]
[ProducesProblem(StatusCodes.Status404NotFound)]
[ProducesProblem(StatusCodes.Status422UnprocessableEntity)]
[ProducesProblem(StatusCodes.Status500InternalServerError)]
[ProducesProblem(StatusCodes.Status503ServiceUnavailable)]
public abstract class ApiControllerBase(ISender sender) : ControllerBase
{
    protected async Task<IResult> Send<T>(IRequest<Result<T>> request, Func<T, IResult> onSuccess)
    {
        return (await sender.Send(request, HttpContext.RequestAborted)).ToHttp(onSuccess);
    }

    protected async Task<IResult> Send(IRequest<Result> command, Func<IResult> onSuccess)
    {
        return (await sender.Send(command, HttpContext.RequestAborted)).ToHttp(onSuccess);
    }

    protected async Task<IResult> SendThenRead<TRead>(IRequest<Result> command, IRequest<Result<TRead>> read, Func<TRead, IResult> onSuccess)
    {
        var done = await sender.Send(command, HttpContext.RequestAborted);
        if (done.TryGetFailure(out var failure)) return ApiProblems.From(failure);
        return await Send(read, onSuccess);
    }

    protected async Task<IResult> SendThenRead<TId, TRead>(IRequest<Result<TId>> command, Func<TId, IRequest<Result<TRead>>> read, Func<TRead, IResult> onSuccess)
    {
        var created = await sender.Send(command, HttpContext.RequestAborted);
        if (!created.TryGetValue(out var id, out var failure)) return ApiProblems.From(failure);
        return await Send(read(id), onSuccess);
    }
}
