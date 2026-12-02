using System.Text.Json;
using System.Xml.Linq;

namespace Bff.Tests;

public class BoundaryTests
{
    private static bool Forbidden(string name)
        => name.StartsWith("Materials.", StringComparison.OrdinalIgnoreCase)
           || name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase)
           || name.StartsWith("Microsoft.Data.SqlClient", StringComparison.OrdinalIgnoreCase)
           || name.StartsWith("MediatR", StringComparison.OrdinalIgnoreCase);

    [Fact]
    public void The_bff_assembly_references_no_service_and_no_database()
        => typeof(Program).Assembly.GetReferencedAssemblies().Select(a => a.Name!).Where(Forbidden).Should().BeEmpty();

    [Fact]
    public void The_bff_project_references_no_other_project_and_nothing_forbidden_even_transitively()
    {
        var directory = Repository.Project();
        var file = XDocument.Load(Path.Combine(directory, Repository.BffProject + ".csproj"));
        file.Descendants("ProjectReference").Select(r => Path.GetFileNameWithoutExtension(r.Attribute("Include")!.Value))
            .Should().BeEmpty();
        file.Descendants("PackageReference").Select(r => r.Attribute("Include")!.Value).Where(Forbidden).Should().BeEmpty();

        using var assets = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory, "obj", "project.assets.json")));
        assets.RootElement.GetProperty("libraries").EnumerateObject().Select(l => l.Name.Split('/')[0]).Where(Forbidden)
            .Should().BeEmpty();
    }
}
