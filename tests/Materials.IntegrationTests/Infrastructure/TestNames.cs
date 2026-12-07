using System.Collections.Concurrent;
using System.Text.Json;

namespace Materials.IntegrationTests.Infrastructure;

// The service addresses a content or a course by its id only. A test gives what it creates a name and asserts on names,
// so an expectation reads as "sen, kurs" instead of a list of GUIDs.
internal static class TestNames
{
    private static readonly ConcurrentDictionary<Guid, string> Known = new();

    public static Guid Named(this Guid id, string name)
    {
        Known[id] = name;
        return id;
    }

    public static string NameOf(Guid id) => Known.TryGetValue(id, out var name) ? name : id.ToString();

    public static string NameOf(JsonElement subject) => NameOf(subject.GetProperty("id").GetGuid());

    public static List<string> Names(this IEnumerable<JsonElement> subjects) => [.. subjects.Select(NameOf)];
}
