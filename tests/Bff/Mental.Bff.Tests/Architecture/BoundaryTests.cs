using System.Reflection;
using System.Text.Json;
using System.Xml.Linq;
using Mental.Bff.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace Mental.Bff.Tests.Architecture;

/// <summary>
/// Granice BFF-a: bezstanowy host MVC bez bazy, bez referencji do projektów serwisu (także <c>Materials.Contracts</c>),
/// EF Core i MediatR — zależy najwyżej od <c>Bff.Common</c>; kontrolery są w tym projekcie, pod <c>v1/materials</c>.
/// </summary>
public class BoundaryTests
{
    private const string Project = "Mental.Bff";
    private static readonly Assembly Bff = typeof(Program).Assembly;

    /// <summary>Projekty serwisu (<c>Materials.*</c>, w tym kontrakty), EF Core, klient SQL i MediatR.</summary>
    private static bool Forbidden(string name)
        => name.StartsWith("Materials.", StringComparison.OrdinalIgnoreCase)
           || name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase)
           || name.StartsWith("Microsoft.Data.SqlClient", StringComparison.OrdinalIgnoreCase)
           || name.StartsWith("MediatR", StringComparison.OrdinalIgnoreCase);

    [Fact]
    public void The_bff_assembly_references_no_service_and_no_database()
        => Bff.GetReferencedAssemblies().Select(a => a.Name!).Where(Forbidden).Should().BeEmpty();

    [Fact]
    public void The_bff_project_depends_only_on_bff_common_even_transitively()
    {
        var directory = Repository.Project(Project);
        var file = XDocument.Load(Path.Combine(directory, Project + ".csproj"));
        file.Descendants("ProjectReference").Select(r => Path.GetFileNameWithoutExtension(r.Attribute("Include")!.Value))
            .Should().Equal("Bff.Common");
        file.Descendants("PackageReference").Select(r => r.Attribute("Include")!.Value).Where(Forbidden).Should().BeEmpty();

        using var assets = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory, "obj", "project.assets.json")));
        assets.RootElement.GetProperty("libraries").EnumerateObject().Select(l => l.Name.Split('/')[0]).Where(Forbidden)
            .Should().BeEmpty();
    }

    [Fact]
    public void Controllers_live_in_the_bff_under_v1_materials()
    {
        var controllers = Bff.GetTypes().Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract).ToList();

        controllers.Select(c => c.Name).Should().BeEquivalentTo(["CatalogController", "MeController"]);
        controllers.Should().AllSatisfy(c => c.GetCustomAttribute<RouteAttribute>()!.Template.Should().StartWith("v1/materials"));
    }

    [Fact]
    public void The_host_fixes_its_own_experience() => MentalExperience.Code.Should().Be("mental");
}
