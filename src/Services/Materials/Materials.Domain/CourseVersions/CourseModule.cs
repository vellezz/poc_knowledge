using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Courses;

namespace Materials.Domain.CourseVersions;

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
