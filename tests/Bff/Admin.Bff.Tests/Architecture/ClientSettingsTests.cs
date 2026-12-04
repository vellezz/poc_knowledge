using System.Text.Json.Nodes;

namespace Admin.Bff.Tests.Architecture;

public class ClientSettingsTests
{
    [Fact]
    public async Task The_settings_cover_only_editorial_endpoints()
    {
        var path = Path.Combine(Repository.Project(), "Clients", "Materials", "materials.refitter");
        var settings = JsonNode.Parse(await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken))!;

        settings["includePathMatches"]!.AsArray().Select(p => p!.GetValue<string>()).Should().Equal("^/v1/editorial/");
        settings["returnIApiResponse"]!.GetValue<bool>().Should().BeFalse();
    }
}
