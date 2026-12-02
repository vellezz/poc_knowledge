using Materials.Application.BuildingBlocks.Time;
using Materials.Application.Storage;
using Materials.Infrastructure.Time;
using Materials.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Materials.IntegrationTests.Storage;

public sealed class StorageModuleTests
{
    [Fact]
    public void Without_the_storage_section_the_storage_is_disabled_and_the_container_builds()
    {
        var services = new ServiceCollection().AddStorage(new ConfigurationBuilder().Build());

        using var provider = services.BuildServiceProvider(validateScopes: true);

        provider.GetService<IMediaStorage>().Should().BeNull();
    }

    [Fact]
    public void With_the_storage_section_the_storage_is_registered()
    {
        using var provider = Build(Valid());

        provider.GetService<IMediaStorage>().Should().BeOfType<S3MediaStorage>();
    }

    [Theory]
    [InlineData("Storage:ServiceUrl", "ftp://host")]
    [InlineData("Storage:PublicEndpoint", "file:///tmp")]
    [InlineData("Storage:Bucket", "")]
    public void Invalid_options_are_rejected(string key, string value)
    {
        var settings = Valid();
        settings[key] = value;
        using var provider = Build(settings);

        provider.Invoking(p => p.GetRequiredService<IOptions<S3StorageOptions>>().Value).Should().Throw<OptionsValidationException>();
    }

    private static Dictionary<string, string?> Valid() => new()
    {
        ["Storage:ServiceUrl"] = "http://localhost:8333",
        ["Storage:Bucket"] = "media",
        ["Storage:AccessKey"] = "a",
        ["Storage:SecretKey"] = "s"
    };

    private static ServiceProvider Build(Dictionary<string, string?> settings)
        => new ServiceCollection()
            .AddSingleton<IClock, SystemClock>()
            .AddSingleton(TimeProvider.System)
            .AddStorage(new ConfigurationBuilder().AddInMemoryCollection(settings).Build())
            .BuildServiceProvider();
}
