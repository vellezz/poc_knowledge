using Materials.Activity;
using Materials.Catalog;
using Materials.Search;

namespace Materials.IntegrationTests;

public class ArchitectureTests
{
    [Fact]
    public void Catalog_and_Activity_do_not_reference_each_other()
    {
        typeof(CatalogDbContext).Assembly.GetReferencedAssemblies().Select(a => a.Name)
            .Should().NotContain("Materials.Activity");
        typeof(ActivityDbContext).Assembly.GetReferencedAssemblies().Select(a => a.Name)
            .Should().NotContain("Materials.Catalog");
    }

    [Fact]
    public void Search_has_no_project_references()
        => typeof(ISearchIndex).Assembly.GetReferencedAssemblies().Select(a => a.Name)
            .Should().NotContain(name => name!.StartsWith("Materials.", StringComparison.Ordinal));
}
