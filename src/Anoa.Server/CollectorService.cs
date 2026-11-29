using Anoa.Core.Collection;

namespace Anoa.Server;

/// <summary>Drives the collector on a short tick; the collector decides what is due.</summary>
internal sealed class CollectorService(Collector collector, ILogger<CollectorService> log) : BackgroundService
{
    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Tick);
        do
        {
            try
            {
                var ran = await collector.RunDueAsync(stoppingToken);
                if (ran != CollectorJobs.None)
                {
                    var s = collector.GetState();
                    log.LogInformation("Poll {Jobs}: {Outcome}{Error}", ran, s.LastOutcome, s.LastError is null ? "" : $" ({s.LastError})");
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                log.LogError(e, "Collector tick failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        await collector.DisposeAsync(); // log out if a boost session is held
    }
}
