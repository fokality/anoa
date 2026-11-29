namespace Anoa.Core.Collection;

public sealed class CollectorOptions
{
    /// <summary>Normal polling interval for status, clients and counters. Adjustable in the UI (1 to 15 minutes).</summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(3);

    /// <summary>Interval for logs and configuration in normal mode.</summary>
    public TimeSpan SlowInterval { get; set; } = TimeSpan.FromMinutes(15);

    public TimeSpan BoostInterval { get; set; } = TimeSpan.FromSeconds(15);

    public TimeSpan BoostSlowInterval { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>Boost switches itself off after this long unless another duration is given.</summary>
    public TimeSpan BoostDuration { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>A pause ends by itself after this long unless another duration is given.</summary>
    public TimeSpan PauseDuration { get; set; } = TimeSpan.FromMinutes(15);

    public static readonly TimeSpan MinInterval = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan MaxInterval = TimeSpan.FromMinutes(15);
}

public enum CollectorMode
{
    Normal,
    Boost,
    Paused,
}

[Flags]
public enum CollectorJobs
{
    None = 0,
    Status = 1,
    Clients = 2,
    Counters = 4,
    Logs = 8,
    Config = 16,
    Fast = Status | Clients | Counters,
    Slow = Logs | Config,
    All = Fast | Slow,
}

public sealed record CollectorState(
    CollectorMode Mode,
    DateTimeOffset? ModeUntil,
    string? PauseReason,
    TimeSpan Interval,
    DateTimeOffset? LastPollAt,
    string? LastOutcome,
    string? LastError,
    DateTimeOffset? NextPollAt,
    bool HoldingSession);
