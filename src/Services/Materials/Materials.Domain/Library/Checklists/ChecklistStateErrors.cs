using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Checklists;

/// <summary>Porażki stanu pozycji listy; kod jest powodem pominięcia zdarzenia klienta.</summary>
public static class ChecklistStateErrors
{
    /// <summary>Para (blok, pozycja) nie należy do list do odhaczania wersji.</summary>
    public static readonly Failure UnknownItem =
        Failure.Conflict("unknown_checklist_item", "Pozycja nie należy do list do odhaczania tej wersji materiału.");
}
