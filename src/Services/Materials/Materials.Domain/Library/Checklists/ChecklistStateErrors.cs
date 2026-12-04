using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Checklists;

public static class ChecklistStateErrors
{
    public static Failure InvalidId(string field) => Failure.Validation(
        ValidationError.ForField(field, "invalid_value", $"Identyfikator ma od 1 do {ChecklistState.MaxIdLength} znaków."));

    public static readonly Failure UnknownItem =
        Failure.Conflict("unknown_checklist_item", "Pozycja nie należy do list do odhaczania tej wersji materiału.");
}
