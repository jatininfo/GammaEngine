namespace GammaEngine.Core.Models;

/// <summary>
/// Combines Greeks, volume, open interest and price for a single option strike.
/// This is the atomic unit flowing through the reactive pipeline.
/// </summary>
public sealed record OptionStrike
{
    public required string InstrumentToken { get; init; }
    public required string Underlying { get; init; }
    public required decimal StrikePrice { get; init; }
    public required string OptionType { get; init; }  // "CE" | "PE"
    public required DateOnly Expiry { get; init; }

    // ── Price ──────────────────────────────────────────────────────────────
    public decimal Ltp { get; init; }
    public decimal Bid { get; init; }
    public decimal Ask { get; init; }

    // ── Greeks (Black-Scholes computed locally for sub-ms freshness) ───────
    public double Delta { get; init; }
    public double Gamma { get; init; }
    public double Theta { get; init; }   // Per-second decay
    public double Vega { get; init; }
    public double ImpliedVolatility { get; init; }

    // ── Volume & OI ────────────────────────────────────────────────────────
    public long Volume { get; init; }
    public long OpenInterest { get; init; }
    public long PrevOpenInterest { get; init; }

    /// <summary>Percentage change in OI since the last snapshot window.</summary>
    public double OiChangePct => PrevOpenInterest == 0
        ? 0
        : (OpenInterest - PrevOpenInterest) / (double)PrevOpenInterest * 100.0;

    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
}
