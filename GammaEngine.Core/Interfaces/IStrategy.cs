using GammaEngine.Core.Models;

namespace GammaEngine.Core.Interfaces;

/// <summary>
/// Pluggable strategy interface. Implement this to add new alpha strategies.
/// The orchestrator will feed MarketSnapshots and collect TradeSignals.
/// </summary>
public interface IStrategy
{
    string Name { get; }
    bool IsEnabled { get; set; }

    /// <summary>
    /// Evaluates a market snapshot and emits zero or more trade signals.
    /// Implementations must be non-blocking and thread-safe.
    /// </summary>
    IEnumerable<TradeSignal> Evaluate(MarketSnapshot snapshot);

    /// <summary>Called once at startup for warm-up / parameter initialisation.</summary>
    Task InitialiseAsync(CancellationToken ct = default);
}
