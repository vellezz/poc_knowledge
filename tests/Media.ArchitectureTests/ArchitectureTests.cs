using System.Reflection;
using System.Text.Json.Nodes;
using Media.Api.Http;
using Media.Application;
using Media.Domain;
using Media.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace Media.ArchitectureTests;

public sealed class ArchitectureTests
{
    private static readonly string[] Methods = ["get", "put", "post", "delete", "patch"];

    private static IEnumerable<string> References(Assembly assembly) => assembly.GetReferencedAssemblies().Select(a => a.Name!);

    [Fact]
    public void The_domain_references_only_the_runtime()
    {
        References(typeof(MediaFile).Assembly).Should().OnlyContain(name => name == "System.Runtime" || name.StartsWith("System.", StringComparison.Ordinal));
    }

    [Fact]
    public void The_application_references_no_persistence_storage_or_web_framework()
    {
        References(typeof(MediaApplication).Assembly).Should().NotContain(name =>
            name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal) || name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal)
            || name.StartsWith("AWSSDK", StringComparison.Ordinal) || name.StartsWith("Azure", StringComparison.Ordinal) || name == "Media.Infrastructure");
    }

    [Fact]
    public void Only_the_infrastructure_storage_uses_the_types_of_a_storage_sdk()
    {
        typeof(DependencyInjection).Assembly.GetTypes()
            .Where(t => t.Namespace != "Media.Infrastructure.Storage")
            .Where(t => t.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                .Any(f => f.FieldType.Namespace is { } ns
                    && (ns.StartsWith("Amazon", StringComparison.Ordinal) || ns.StartsWith("Azure", StringComparison.Ordinal))))
            .Should().BeEmpty();
    }

    [Fact]
    public void Every_controller_derives_from_the_api_controller_base()
    {
        typeof(Program).Assembly.GetTypes().Where(t => t.Name.EndsWith("Controller", StringComparison.Ordinal) && !t.IsAbstract)
            .Should().NotBeEmpty().And.OnlyContain(t => t.IsSubclassOf(typeof(ApiControllerBase)) && t.IsSubclassOf(typeof(ControllerBase)));
    }

    [Fact]
    public void Operation_ids_are_controller_and_action_and_unique()
    {
        var ids = Document()["paths"]!.AsObject()
            .SelectMany(path => path.Value!.AsObject().Where(op => Methods.Contains(op.Key)))
            .Select(op => (string?)op.Value!["operationId"])
            .ToList();

        ids.Should().NotContainNulls().And.OnlyHaveUniqueItems();
        ids.Should().AllSatisfy(id => id.Should().MatchRegex("^[A-Z][A-Za-z]+_[A-Z][A-Za-z]+$"));
        ids.Should().Contain(["Media_Upload", "Media_Lookup", "MediaResolve_Resolve", "MediaTexts_PutSubtitles"]);
    }

    private static JsonNode Document()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Materials.sln")))
            directory = directory.Parent;
        var root = directory?.FullName ?? throw new InvalidOperationException("Nie znaleziono katalogu repozytorium (Materials.sln).");
        return JsonNode.Parse(File.ReadAllText(Path.Combine(root, "src", "Services", "Media", "Media.Api", "openapi", "Media.Api.json")))!;
    }
}
