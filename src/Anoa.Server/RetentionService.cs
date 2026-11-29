using System.Text.Json;
using Anoa.Core.Storage;

namespace Anoa.Server;

/// <summary>Rolls up and prunes history: a minute after start, then every hour.</summary>
internal sealed class RetentionService(AnoaDatabase db, RetentionPolicy policy, TimeProvider time, ILogger<RetentionService> log) : BackgroundService
{
    public const string LastRunKey = "retention.last_run";
    private readonly SemaphoreSlim _gate = new(1, 1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMinutes(1), time, stoppingToken);
            using var timer = new PeriodicTimer(TimeSpan.FromHours(1), time);
            do await RunAsync(stoppingToken);
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    public async Task<RetentionResult?> RunAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var result = await Task.Run(() => db.RunRetention(policy, time.GetUtcNow()), ct);
            db.SetSetting(LastRunKey, JsonSerializer.Serialize(result, AnoaJson.Options));
            if (result.RawRowsDeleted + result.HourlyRowsDeleted + result.LogsDeleted > 0)
                log.LogInformation("Retention: rolled up {Hours} hours and {Days} days, deleted {Raw} raw rows, {Hourly} hourly rows, {Logs} debug log lines in {Ms} ms",
                    result.HoursRolledUp, result.DaysRolledUp, result.RawRowsDeleted, result.HourlyRowsDeleted, result.LogsDeleted, (int)result.Took.TotalMilliseconds);
            return result;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogError(e, "Retention run failed.");
            return null;
        }
        finally
        {
            _gate.Release();
        }
    }

    public RetentionResult? LastRun() =>
        db.GetSetting(LastRunKey) is { } json ? JsonSerializer.Deserialize<RetentionResult>(json, AnoaJson.Options) : null;
}

internal static class AnoaJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}
