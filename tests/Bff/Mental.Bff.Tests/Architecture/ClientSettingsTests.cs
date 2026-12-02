using System.Text.Json.Nodes;

namespace Mental.Bff.Tests.Architecture;

public class ClientSettingsTests
{
    [Fact]
    public async Task The_settings_generate_a_typed_client_of_reader_endpoints_from_the_committed_service_document()
    {
        var path = Path.Combine(Repository.Project(), "Clients", "Materials", "materials.refitter");
        var settings = JsonNode.Parse(await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken))!;

        settings["openApiPath"]!.GetValue<string>().Should().Be("../../../../Services/Materials/Materials.Api/openapi/Materials.Api.json");
        settings["outputFolder"]!.GetValue<string>().Should().Be("./Generated");
        settings["generateContracts"]!.GetValue<bool>().Should().BeTrue();
        settings["returnIApiResponse"]!.GetValue<bool>().Should().BeFalse();
        settings["includePathMatches"]!.AsArray().Select(p => p!.GetValue<string>()).Should().Equal("^/v1/catalog/", "^/v1/me/");
    }
}
