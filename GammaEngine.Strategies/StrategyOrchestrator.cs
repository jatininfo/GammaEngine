using GammaEngine.Core.Interfaces;
using GammaEngine.Core.Models;
using Microsoft.Extensions.Logging;

namespace GammaEngine.Strategies;

/// <summary>
/// Aggregates signals from all registered IStrategy implementations.
/// Provides signal deduplication and strength filtering before forwarding
/// to the SmartRouter.
/// </summary>
public sealed class StrategyOrchestrator
{
    private readonly IReadOnlyList<IStrategy> _strategies;
    private readonly ILogger<StrategyOrchestrator> _logger;

    // Dedup: same instrument should not fire twice within 30s
    private readonly Dictionary<string, DateTimeOffset> _lastSignalTime = new();
    private static readonly TimeSpan SignalCooldown = TimeSpan.FromSeconds(30);

    public StrategyOrchestrator(
        IEnumerable<IStrategy> strategies,
        ILogger<StrategyOrchestrator> logger)
    {
        _strategies = strategies.ToList();
        _logger     = logger;
    }

    public async Task InitialiseAllAsync(CancellationToken ct = default)
    {
        foreach (var s in _strategies)
            await s.InitialiseAsync(ct);

        _logger.LogInformation("[Orchestrator] {Count} strategies ready: {Names}",
            _strategies.Count, string.Join(", ", _strategies.Select(s => s.Name)));
    }

    /// <summary>
    /// Runs all enabled strategies against the snapshot and emits
    /// deduplicated signals above the minimum strength threshold.
    /// </summary>
    public IEnumerable<TradeSignal> Process(MarketSnapshot snapshot,
        SignalStrength minStrength = SignalStrength.Moderate)
    {
        var now = DateTimeOffset.UtcNow;
        var seen = new HashSet<string>();

        foreach (var strategy in _strategies.Where(s => s.IsEnabled))
        {
            IEnumerable<TradeSignal> signals;
            try
            {
                signals = strategy.Evaluate(snapshot);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Orchestrator] Strategy {Name} threw", strategy.Name);
                continue;
            }

            foreach (var signal in signals)
            {
                if (signal.Strength < minStrength) continue;

                var key = $"{signal.Strike.InstrumentToken}:{signal.Direction}";

                // Cooldown check
                if (_lastSignalTime.TryGetValue(key, out var last) &&
                    (now - last) < SignalCooldown)
                    continue;

                // Dedup within this batch
                if (!seen.Add(key)) continue;

                _lastSignalTime[key] = now;
                yield return signal;
            }
        }
    }
}
