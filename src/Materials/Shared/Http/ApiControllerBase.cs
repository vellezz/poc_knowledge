using Materials.Shared.Domain;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Materials.Shared.Http;

/// <summary>
/// Baza kontrolerów serwisu: akcja wiąże żądanie, wysyła komendę lub zapytanie przez <see cref="ISender"/> i zamienia
/// wynik na odpowiedź jedną ścieżką — sukces przez podaną projekcję, porażka jako problem
/// (<see cref="ApiProblems.ToHttp{T}"/>). Kontroler nie podejmuje decyzji o statusach.
/// </summary>
[ApiController]
public abstract class ApiControllerBase(ISender sender) : ControllerBase
{
    /// <summary>Wysyła żądanie i mapuje wynik: sukces przez <paramref name="onSuccess"/>, porażka jako <c>problem+json</c>.</summary>
    protected async Task<IResult> Send<T>(IRequest<Result<T>> request, Func<T, IResult> onSuccess)
        => (await sender.Send(request, HttpContext.RequestAborted)).ToHttp(onSuccess);
}
