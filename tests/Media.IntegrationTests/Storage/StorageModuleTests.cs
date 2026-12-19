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

    [Fact]
    public void The_azure_provider_needs_only_its_own_section()
    {
        using var provider = Build(Azure("DefaultEndpointsProtocol=https;AccountName=media;AccountKey=a2V5;EndpointSuffix=core.windows.net"));

        provider.GetService<IMediaStorage>().Should().BeOfType<AzureBlobMediaStorage>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("to nie jest connection string")]
    [InlineData("BlobEndpoint=https://media.blob.core.windows.net;SharedAccessSignature=sv=1")] // no account key, so nothing can be signed
    public void An_azure_connection_string_without_an_account_key_is_rejected(string connectionString)
    {
        using var provider = Build(Azure(connectionString));

        provider.Invoking(p => p.GetRequiredService<IOptions<AzureBlobStorageOptions>>().Value).Should().Throw<OptionsValidationException>()
            .WithMessage("*ConnectionString*").Which.Message.Should().NotContain("SharedAccessSignature");
    }

    [Fact]
    public void The_dfs_provider_needs_only_its_own_section()
    {
        using var provider = Build(Dfs(new string('k', 32)));

        provider.GetService<IMediaStorage>().Should().BeOfType<DfsMediaStorage>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("za-krotki-klucz")]
    public void A_dfs_signing_key_shorter_than_32_bytes_is_rejected(string key)
    {
        using var provider = Build(Dfs(key));

        provider.Invoking(p => p.GetRequiredService<IOptions<DfsStorageOptions>>().Value).Should().Throw<OptionsValidationException>()
            .WithMessage("*Storage:Dfs:UrlSigningKey*");
    }

    private static Dictionary<string, string?> Dfs(string key) => new()
    {
        ["Storage:Provider"] = "Dfs",
        ["Storage:Dfs:RootPath"] = "/mnt/media",
        ["Storage:Dfs:UrlSigningKey"] = key,
    };

    private static Dictionary<string, string?> Azure(string connectionString) => new()
    {
        ["Storage:Provider"] = "AzureBlob",
        ["Storage:AzureBlob:ConnectionString"] = connectionString,
        ["Storage:AzureBlob:Container"] = "media",
    };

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
