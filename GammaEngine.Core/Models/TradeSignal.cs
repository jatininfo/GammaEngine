namespace GammaEngine.Core.Models;

public enum SignalDirection { Buy, Sell }
public enum SignalStrength { Weak, Moderate, Strong }

/// <summary>
/// Standardised output from any IStrategy implementation.
/// The StrategyOrchestrator aggregates these before forwarding to the SmartRouter.
/// </summary>
public sealed record TradeSignal
{
    public required string StrategyName { get; init; }
    public required OptionStrike Strike { get; init; }
    public required SignalDirection Direction { get; init; }
    public required SignalStrength Strength { get; init; }

    /// <summary>Suggested limit price = LTP + 0.05 (Slippage Sniper).</summary>
    public decimal SuggestedLimitPrice => Direction == SignalDirection.Buy
        ? Strike.Ltp + 0.05m
        : Strike.Ltp - 0.05m;

    /// <summary>
    /// Expected P&L justification: (Δ·v + ½Γ·v²) > |Θ|
    /// where v = volume-velocity z-score.
    /// </summary>
    public double GammaExpansionScore { get; init; }

    public string? Rationale { get; init; }
    public DateTimeOffset GeneratedAt { get; init; } = DateTimeOffset.UtcNow;
}
