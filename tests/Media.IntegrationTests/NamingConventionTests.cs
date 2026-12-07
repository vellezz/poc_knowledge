using Media.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Media.IntegrationTests;

public sealed class NamingConventionTests
{
    [Fact]
    public void The_model_follows_the_naming_convention_with_table_prefixes()
    {
        NamingConventionVerifier.Verify(WriteModel()).Should().BeEmpty();
    }

    [Fact]
    public void The_model_keeps_its_tables_in_the_media_schema()
    {
        WriteModel().GetEntityTypes().Select(e => e.GetSchema()).Should().OnlyContain(schema => schema == MediaDbContext.Schema);
    }

    private static IModel WriteModel()
    {
        using var db = new DesignTimeDbContextFactory().CreateDbContext([]);
        return db.GetService<IDesignTimeModel>().Model;
    }
}
