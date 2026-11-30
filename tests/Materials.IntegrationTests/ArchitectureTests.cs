using Materials.Activity;
using Materials.Catalog;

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
}
