using System.Reactive.Linq;
using GammaEngine.Core.Interfaces;
using GammaEngine.Execution;
using GammaEngine.Strategies;
using Microsoft.Extensions.Logging;

namespace GammaEngine.App;

/// <summary>
/// Core reactive trading loop built on Rx.NET.
///
/// Pipeline:
///   Dhan option chain poll (every 5s)
///     → MarketSnapshot
///       → StrategyOrchestrator.Process()
///         → SmartRouter.RouteAsync()
///           → TickLogger (every tick)
///
/// Market hours: 09:15 – 15:30 IST
/// </summary>
public sealed class TradingRunner : IAsyncDisposable
{
    private readonly IBroker _dataBroker;
    private readonly StrategyOrchestrator _orchestrator;
    private readonly SmartRouter _router;
    private readonly SignalApprovalCoordinator _coordinator;
    private readonly RiskManager _risk;
    private readonly ILogger<TradingRunner> _logger;

    private IDisposable? _subscription;
    private readonly CancellationTokenSource _cts = new();

    // Config
    private const string Underlying      = "NIFTY";
    private const int    OrderQuantity   = 65;     // 1 lot Nifty
    private const int    PollIntervalSec = 30;

    public TradingRunner(
        IBroker dataBroker,
        StrategyOrchestrator orchestrator,
        SmartRouter router,
        SignalApprovalCoordinator coordinator,
        RiskManager risk,
        ILogger<TradingRunner> logger)
    {
        _dataBroker   = dataBroker;
        _orchestrator = orchestrator;
        _router       = router;
        _coordinator  = coordinator;
        _risk         = risk;
        _logger       = logger;
    }

    public async Task RunAsync(CancellationToken externalCt = default)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(externalCt, _cts.Token);

        await _dataBroker.ConnectAsync(linked.Token);
        await _orchestrator.InitialiseAllAsync(linked.Token);

        _logger.LogInformation(
            "🚀 GammaEngine started | Underlying={U} | Lot={L} | Poll={P}s",
            Underlying, OrderQuantity, PollIntervalSec);

        // Reactive polling: emit a MarketSnapshot every PollIntervalSec seconds
        _subscription = Observable
            .Interval(TimeSpan.FromSeconds(60))
            //.Where(_ => IsMarketOpen())
            .SelectMany(_ => Observable.FromAsync(ct =>
                _dataBroker.GetOptionChainAsync(Underlying, 0, ct)))
            .Do(snap => UpdateMtm(linked.Token))
            .SelectMany(snap => _orchestrator.Process(snap).ToObservable())
            .Subscribe(
                signal => _ = _coordinator.ProcessAndRouteAsync(new[] { signal }, linked.Token),
                ex     => _logger.LogError(ex, "Reactive pipeline error"),
                ()     => _logger.LogInformation("Reactive pipeline completed.")
            );

        // Block until cancellation
        try
        {
            await Task.Delay(Timeout.Infinite, linked.Token);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("🛑 TradingRunner shutting down.");
        }
    }

    /// <summary>NSE market hours: 09:15 – 15:30 IST (UTC+5:30)</summary>
    private static bool IsMarketOpen()
    {
        var ist = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
        var now = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, ist).TimeOfDay;
        return now >= new TimeSpan(9, 15, 0) && now <= new TimeSpan(15, 30, 0)
               && DateTime.Today.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);
    }

    private void UpdateMtm(CancellationToken ct)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                var mtm = await _dataBroker.GetDayMtmAsync(ct);
                _risk.UpdateMtm(mtm);
            }
            catch { /* non-critical */ }
        }, ct);
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        _subscription?.Dispose();
        await _dataBroker.DisconnectAsync();
        _cts.Dispose();
    }
}
