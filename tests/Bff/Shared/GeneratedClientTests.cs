using System.Diagnostics;
using System.Text.Json.Nodes;

namespace Bff.Tests;

public class GeneratedClientTests
{
    public static TheoryData<string> Clients()
        => [.. Directory.GetFiles(Path.Combine(Repository.Project(), "Clients"), "*.refitter", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(Repository.Project(), path))];

    [Theory]
    [MemberData(nameof(Clients))]
    public async Task The_committed_client_is_what_refitter_generates_from_the_committed_openapi_document(string settingsFile)
    {
        var root = Repository.Root();
        var settingsPath = Path.Combine(Repository.Project(), settingsFile);
        var clientDirectory = Path.GetDirectoryName(settingsPath)!;
        var settings = JsonNode.Parse(await File.ReadAllTextAsync(settingsPath, Ct))!.AsObject();

        var output = Directory.CreateTempSubdirectory("bff-refitter-");
        try
        {
            var openApi = Path.GetFullPath(Path.Combine(clientDirectory, settings["openApiPath"]!.GetValue<string>()));
            File.Exists(openApi).Should().BeTrue(openApi);
            var fileName = settings["outputFilename"]!.GetValue<string>();
            var committedFolder = settings["outputFolder"]!.GetValue<string>();
            settings["openApiPath"] = openApi;
            settings["outputFolder"] = output.FullName;
            var temporarySettings = Path.Combine(output.FullName, Path.GetFileName(settingsPath));
            await File.WriteAllTextAsync(temporarySettings, settings.ToJsonString(), Ct);

            await RunAsync(root, "tool", "restore");
            await RunAsync(root, "tool", "run", "refitter", "--settings-file", temporarySettings, "--no-logging");

            var generated = await File.ReadAllTextAsync(Path.Combine(output.FullName, fileName), Ct);
            var committed = await File.ReadAllTextAsync(Path.Combine(clientDirectory, committedFolder, fileName), Ct);
            Normalize(generated).Should().Be(Normalize(committed),
                $"klient w Generated/ musi być wygenerowany z bieżącego {Path.GetFileName(openApi)} — uruchom Refittera i zatwierdź wynik");
        }
        finally
        {
            output.Delete(recursive: true);
        }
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
