using Materials.Catalog.Domain.Courses;
using Materials.Catalog.Domain.Contents;
using Materials.Catalog.Domain.ContentVersions;

namespace Materials.Catalog.Domain.CourseVersions;

/// <summary>Moduł kursu na pozycji <see cref="Order"/>: tytuł i lekcje w kolejności.</summary>
public sealed class CourseModule
{
    private readonly List<Lesson> _lessons = [];

    private CourseModule()
    {
        Title = string.Empty;
    }

    private CourseModule(int order, string title)
    {
        Id = CourseModuleId.New();
        Order = order;
        Title = title;
    }

    public CourseModuleId Id { get; private set; }

    public int Order { get; private set; }

    public string Title { get; private set; }

    public IReadOnlyCollection<Lesson> Lessons => _lessons;

    internal static CourseModule Create(int order, string title) => new(order, title);

    /// <summary>Kopia do nowej wersji: nowe identyfikatory modułu i lekcji, te same pozycje.</summary>
    internal CourseModule Copy()
    {
        var copy = new CourseModule(Order, Title);
        copy._lessons.AddRange(_lessons.OrderBy(l => l.Order).Select(l => new Lesson(l.ContentId, l.Order)));
        return copy;
    }

    internal void Revise(int order, string title, IReadOnlyList<ContentId> contentIds)
    {
        Order = order;
        Title = title;

        // Lekcja, która zostaje w module, zachowuje identyfikator; nowa dostaje nowy.
        var kept = _lessons.ToDictionary(l => l.ContentId);
        for (var j = 0; j < contentIds.Count; j++)
        {
            if (kept.Remove(contentIds[j], out var lesson))
            {
                lesson.MoveTo(j);
            }
            else
            {
                _lessons.Add(new Lesson(contentIds[j], j));
            }
        }

        foreach (var removed in kept.Values)
        {
            _lessons.Remove(removed);
        }
    }
}
