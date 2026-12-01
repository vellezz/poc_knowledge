namespace Materials.Activity.Domain.Checklists;

public interface IChecklistStateRepository
{
    /// <summary>
    /// Zapis stanu pozycji regułą <see cref="Common.LatestWins"/>: zmienia zapisany stan, gdy nie jest późniejszy, albo dodaje
    /// nowy do zapisu jednostki pracy; <c>true</c>, gdy stan się zmienił.
    /// </summary>
    Task<bool> ApplyLatestAsync(ChecklistState state, CancellationToken ct);
}
