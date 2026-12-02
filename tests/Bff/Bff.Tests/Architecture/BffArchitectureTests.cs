extern alias fizjo;
extern alias mental;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Xml.Linq;
using Bff.Experience.Shared.Composition;
using Bff.Tests.Infrastructure;
using Materials.ArchitectureTests;
using Microsoft.AspNetCore.Mvc;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace Bff.Tests.Architecture;

/// <summary>
/// Reguły BFF-ów experience: bezstanowe hosty MVC bez bazy, bez referencji do serwisu, <c>Materials.Contracts</c> i EF
/// Core; żadnych endpointów minimal API; hosty to samo składanie (cała logika w <c>Bff.Experience.Shared</c>).
/// </summary>
public class BffArchitectureTests
{
    private static readonly Assembly Shared = typeof(BffExperience).Assembly;
    private static readonly Assembly Mental = typeof(mental::Program).Assembly;
    private static readonly Assembly Fizjo = typeof(fizjo::Program).Assembly;

    public static TheoryData<string> Projects => ["Bff.Experience.Shared", "Mental.Bff", "Fizjo.Bff"];

    private static Assembly ByName(string name) => name switch
    {
        "Bff.Experience.Shared" => Shared,
        "Mental.Bff" => Mental,
        "Fizjo.Bff" => Fizjo,
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
    };

    private static string ProjectDirectory(string project) => Path.Combine(Repository.Root(), "src", "Bff", project);

    /// <summary>Projekty serwisu (<c>Materials.*</c>, w tym kontrakty), EF Core, klient SQL i MediatR.</summary>
    private static bool Forbidden(string name)
        => name.StartsWith("Materials.", StringComparison.OrdinalIgnoreCase)
           || name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase)
           || name.StartsWith("Microsoft.Data.SqlClient", StringComparison.OrdinalIgnoreCase)
           || name.StartsWith("MediatR", StringComparison.OrdinalIgnoreCase);

    [Theory]
    [MemberData(nameof(Projects))]
    public void No_bff_assembly_references_the_service_its_contracts_or_a_database(string project)
        => ByName(project).GetReferencedAssemblies().Select(a => a.Name!).Where(Forbidden).Should().BeEmpty();

    [Theory]
    [MemberData(nameof(Projects))]
    public void No_bff_project_depends_on_the_service_its_contracts_or_a_database_even_transitively(string project)
    {
        var directory = ProjectDirectory(project);

        var file = XDocument.Load(Path.Combine(directory, project + ".csproj"));
        file.Descendants("ProjectReference").Select(r => Path.GetFileNameWithoutExtension(r.Attribute("Include")!.Value))
            .Should().BeSubsetOf(["Bff.Experience.Shared"], "BFF experience zależy najwyżej od wspólnej biblioteki BFF");
        file.Descendants("PackageReference").Select(r => r.Attribute("Include")!.Value).Where(Forbidden).Should().BeEmpty();

        // Zależności przechodnie: plik zasobów przywracania (biblioteki i projekty, które trafią do wyjścia).
        using var assets = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory, "obj", "project.assets.json")));
        assets.RootElement.GetProperty("libraries").EnumerateObject().Select(l => l.Name.Split('/')[0]).Where(Forbidden)
            .Should().BeEmpty();
    }

    /// <summary>Typy, których metody mapują endpointy minimal API (jak w testach stylu API serwisu).</summary>
    private static readonly string[] MinimalApiTypes =
    [
        "Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions",
        "Microsoft.AspNetCore.Routing.EndpointRouteBuilderExtensions",
        "Microsoft.AspNetCore.Builder.FallbackEndpointRouteBuilderExtensions",
        "Microsoft.AspNetCore.Http.EndpointFilterExtensions",
        "Microsoft.AspNetCore.Routing.RouteGroupBuilder",
        "Microsoft.AspNetCore.Builder.RouteHandlerBuilder",
    ];

    [Theory]
    [MemberData(nameof(Projects))]
    public void No_minimal_api_endpoint_is_mapped(string project)
        => CallSites.Of(ByName(project))
            .Where(c => MinimalApiTypes.Contains(c.DeclaringNamespace + "." + c.DeclaringType))
            .Select(c => $"{c.Caller} -> {c.DeclaringType}.{c.Method}")
            .Should().BeEmpty();

    [Fact]
    public void Every_bff_endpoint_is_a_controller_action_under_v1_materials()
    {
        var controllers = Shared.GetTypes().Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract).ToList();
        controllers.Should().NotBeEmpty();
        controllers.Select(c => c.GetCustomAttribute<RouteAttribute>()?.Template)
            .Should().AllSatisfy(template => template.Should().StartWith("v1/materials"));
    }

    [Theory]
    [InlineData("Mental.Bff")]
    [InlineData("Fizjo.Bff")]
    public void A_host_is_only_its_program_and_configuration(string project)
    {
        var directory = ProjectDirectory(project);
        Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .Should().Equal("Program.cs");

        ByName(project).GetTypes()
            .Where(t => t.GetCustomAttribute<CompilerGeneratedAttribute>() is null && !t.Name.StartsWith('<'))
            .Select(t => t.FullName)
            .Should().Equal("Program");
    }

    /// <summary>Program hosta woła wyłącznie składanie: utworzenie hosta, wspólne Add/Use BFF-a experience, uruchomienie.</summary>
    [Theory]
    [InlineData("Mental.Bff")]
    [InlineData("Fizjo.Bff")]
    public void A_host_program_does_nothing_but_compose_the_shared_bff(string project)
    {
        string[] allowed =
        [
            "Microsoft.AspNetCore.Builder.WebApplication",
            "Microsoft.AspNetCore.Builder.WebApplicationBuilder",
            "Bff.Experience.Shared.Composition.ExperienceBffComposition",
            "System.Object",
        ];

        CallSites.Of(ByName(project))
            .Select(c => c.DeclaringNamespace + "." + c.DeclaringType)
            .Where(type => !allowed.Contains(type))
            .Should().BeEmpty();
    }

    [Theory]
    [InlineData("Mental.Bff", "mental")]
    [InlineData("Fizjo.Bff", "fizjo")]
    public void Each_host_fixes_its_own_experience_code(string project, string experience)
    {
        using var module = ModuleDefinition.ReadModule(ByName(project).Location);
        var literals = module.Types.SelectMany(t => t.Methods).Where(m => m.HasBody)
            .SelectMany(m => m.Body.Instructions)
            .Where(i => i.OpCode == OpCodes.Ldstr)
            .Select(i => (string)i.Operand)
            .ToList();

        literals.Should().Equal(experience);
    }

}
