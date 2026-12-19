using Media.Application.Ports;
using Media.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Media.IntegrationTests.Storage;

public sealed class StorageModuleTests
{
    [Fact]
    public void Without_the_storage_section_the_options_are_invalid()
    {
        using var provider = Build([]);

        provider.Invoking(p => p.GetRequiredService<IOptions<S3StorageOptions>>().Value).Should().Throw<OptionsValidationException>();
    }

    [Fact]
    public void With_the_storage_section_the_storage_is_registered()
    {
        using var provider = Build(Valid());

        provider.GetService<IMediaStorage>().Should().BeOfType<S3MediaStorage>();
    }

    [Theory]
    [InlineData("Storage:S3:ServiceUrl", "ftp://host")]
    [InlineData("Storage:S3:PublicEndpoint", "file:///tmp")]
    [InlineData("Storage:S3:Bucket", "")]
    public void Invalid_options_are_rejected(string key, string value)
    {
        var settings = Valid();
        settings[key] = value;
        using var provider = Build(settings);

        provider.Invoking(p => p.GetRequiredService<IOptions<S3StorageOptions>>().Value).Should().Throw<OptionsValidationException>();
    }

    [Fact]
    public void Without_a_provider_the_default_is_S3()
    {
        var settings = Valid();
        settings.Remove("Storage:Provider");
        using var provider = Build(settings);

        provider.GetService<IMediaStorage>().Should().BeOfType<S3MediaStorage>();
        provider.GetRequiredService<IStorageProbe>().Should().BeSameAs(provider.GetRequiredService<IMediaStorage>());
    }

    [Fact]
    public void An_unknown_provider_stops_the_registration()
    {
        var settings = Valid();
        settings["Storage:Provider"] = "Ftp";

        FluentActions.Invoking(() => Build(settings)).Should().Throw<InvalidOperationException>().WithMessage("*Storage:Provider*Ftp*");
    }

    private static Dictionary<string, string?> Valid() => new()
    {
        ["Storage:Provider"] = "S3",
        ["Storage:S3:ServiceUrl"] = "http://localhost:8333",
        ["Storage:S3:Bucket"] = "media",
        ["Storage:S3:AccessKey"] = "a",
        ["Storage:S3:SecretKey"] = "s"
    };

    private static ServiceProvider Build(Dictionary<string, string?> settings)
        => new ServiceCollection()
            .AddSingleton(TimeProvider.System)
            .AddStorage(new ConfigurationBuilder().AddInMemoryCollection(settings).Build())
            .BuildServiceProvider();
}
