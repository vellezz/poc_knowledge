namespace Materials.Tests.Integration.Messaging;

/// <summary>
/// Czekanie na warunek stanu zewnętrznego (broker, kolejka, sprawdzenie zdrowia), którego nie da się zasygnalizować:
/// sprawdzanie co chwilę aż do skutku albo do limitu — nigdy stałe uśpienie zakładające, że coś już się stało.
/// </summary>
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
