using Materials.Domain.BuildingBlocks;

namespace Materials.Domain.Library.Checklists;

public static class ChecklistStateErrors
{
    public static readonly Failure UnknownItem =
        Failure.Conflict("unknown_checklist_item", "Pozycja nie należy do list do odhaczania tej wersji materiału.");
}
