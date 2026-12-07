using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Media.IntegrationTests.Infrastructure;

// Every test host is created here. Program's own Run() owns the host as well: it starts it on another thread as soon as it is built
// and disposes it when the start fails or when the factory stops it. Both settings below keep that second owner from failing a test.
public class TestHost<TEntryPoint> : WebApplicationFactory<TEntryPoint> where TEntryPoint : class
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // No Windows Event Log: it is the only default provider that throws on a line logged after its disposal,
        // and the stop of the factory can still be logging (the bus warns that it never started) when Run() has disposed the host.
        builder.ConfigureLogging(logging => logging.ClearProviders().AddConsole().AddDebug());
        builder.ConfigureServices(services => services.AddSingleton<IHostLifetime, StartGate>());
    }

    // Replaces the base, which also applies the port of UseKestrel(int) here: a Kestrel test host names its endpoint
    // with UseKestrel(options => options.Listen(...)) instead.
    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = builder.Build();
        var start = host.StartAsync(); // returns once the factory listens for the outcome of the start
        ((StartGate)host.Services.GetRequiredService<IHostLifetime>()).Open();
        start.GetAwaiter().GetResult();
        return host;
    }

    // Holds the start of the host until the factory listens for its outcome; a start that failed earlier
    // left the factory with a disposed container instead of the error of the start.
    private sealed class StartGate : IHostLifetime
    {
        private readonly TaskCompletionSource _open = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Open()
        {
            _open.TrySetResult();
        }

        public Task WaitForStartAsync(CancellationToken cancellationToken)
        {
            return _open.Task;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}
