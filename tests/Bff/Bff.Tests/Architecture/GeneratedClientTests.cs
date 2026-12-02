using System.Diagnostics;
using System.Text.Json.Nodes;

using Bff.Tests.Infrastructure;

namespace Bff.Tests.Architecture;

/// <summary>
/// Zgodność klienta serwisu z zatwierdzonym OpenAPI: test uruchamia Refitter (narzędzie lokalne z
/// <c>dotnet-tools.json</c>) z zatwierdzonymi ustawieniami <c>materials.refitter</c> na zatwierdzonym
/// <c>src/Services/Materials/Materials.Api/openapi/Materials.Api.json</c> i porównuje wynik z zatwierdzonym <c>Generated/IMaterialsApi.cs</c>.
/// Zmiana API serwisu bez ponownego wygenerowania klienta (albo ręczna zmiana wygenerowanego pliku) nie przechodzi.
/// Odświeżenie: <c>dotnet refitter --settings-file src/Bff/Bff.Experience.Shared/Clients/Materials/materials.refitter</c>.
/// </summary>
public class GeneratedClientTests
{
    private const string ClientDirectory = "src/Bff/Bff.Experience.Shared/Clients/Materials";

    [Fact]
    public async Task The_committed_client_is_what_refitter_generates_from_the_committed_openapi_document()
    {
        var root = Repository.Root();
        var clientDirectory = Path.Combine(root, ClientDirectory);
        var settingsPath = Path.Combine(clientDirectory, "materials.refitter");
        var settings = JsonNode.Parse(await File.ReadAllTextAsync(settingsPath, Ct))!.AsObject();

        // Te same ustawienia, tylko ścieżki bezwzględne: wejście to zatwierdzony dokument, wynik idzie do katalogu tymczasowego.
        var output = Directory.CreateTempSubdirectory("bff-refitter-");
        try
        {
            var openApi = Path.GetFullPath(Path.Combine(clientDirectory, settings["openApiPath"]!.GetValue<string>()));
            File.Exists(openApi).Should().BeTrue(openApi);
            var fileName = settings["outputFilename"]!.GetValue<string>();
            var committedFolder = settings["outputFolder"]!.GetValue<string>();
            settings["openApiPath"] = openApi;
            settings["outputFolder"] = output.FullName;
            var temporarySettings = Path.Combine(output.FullName, "materials.refitter");
            await File.WriteAllTextAsync(temporarySettings, settings.ToJsonString(), Ct);

            await RunAsync(root, "tool", "restore");
            await RunAsync(root, "tool", "run", "refitter", "--settings-file", temporarySettings, "--no-logging");

            var generated = await File.ReadAllTextAsync(Path.Combine(output.FullName, fileName), Ct);
            var committed = await File.ReadAllTextAsync(
                Path.Combine(clientDirectory, committedFolder, fileName), Ct);
            Normalize(generated).Should().Be(Normalize(committed),
                "klient w Generated/ musi być wygenerowany z bieżącego Materials.Api.json — uruchom Refittera i zatwierdź wynik");
        }
        finally
        {
            output.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task The_settings_generate_into_generated_from_the_committed_service_document()
    {
        var settings = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(Repository.Root(), ClientDirectory, "materials.refitter"), Ct))!;

        settings["openApiPath"]!.GetValue<string>().Should().Be("../../../../Services/Materials/Materials.Api/openapi/Materials.Api.json");
        settings["outputFolder"]!.GetValue<string>().Should().Be("./Generated");
        settings["generateContracts"]!.GetValue<bool>().Should().BeFalse("BFF przekazuje odpowiedzi bez deserializacji");
    }

    private static string Normalize(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd();

    private static async Task RunAsync(string workingDirectory, params string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        start.Environment["DOTNET_NOLOGO"] = "1";

        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync(Ct);
        var stderr = process.StandardError.ReadToEndAsync(Ct);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
        await process.WaitForExitAsync(timeout.Token);
        process.ExitCode.Should().Be(0, $"dotnet {string.Join(' ', arguments)}:\n{await stdout}\n{await stderr}");
    }


    private static CancellationToken Ct => TestContext.Current.CancellationToken;
}
