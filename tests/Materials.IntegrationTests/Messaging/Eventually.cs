namespace Materials.IntegrationTests.Messaging;

internal static class Eventually
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(100);

    public static async Task ThatAsync(Func<Task<bool>> condition, TimeSpan timeout, string description)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (!await condition())
        {
            if (DateTimeOffset.UtcNow > deadline)
                throw new TimeoutException($"Nie doczekano się w {timeout}: {description}.");
            await Task.Delay(Interval, TestContext.Current.CancellationToken);
        }
    }
}
