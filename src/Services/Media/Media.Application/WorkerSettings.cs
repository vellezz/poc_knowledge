namespace Media.Application;

public sealed record WorkerSettings(
    TimeSpan StatusCheckInterval, TimeSpan RetryDelay, int MaxAttempts, TimeSpan ConversionTimeout, TimeSpan AbandonedUploadAfter);
