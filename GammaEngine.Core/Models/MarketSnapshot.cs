using System;
using System.Collections.Generic;
using System.Linq;

namespace GammaEngine.Core.Models;

/// <summary>
/// Point-in-time view of the entire Nifty 50 option chain.
/// Produced by the MarketSnapshot aggregator which merges Dhan Greeks
/// with Zerodha live ticks.
/// </summary>
public sealed class MarketSnapshot
{
    public required string Underlying { get; init; }
    public required decimal UnderlyingLtp { get; init; }
    public required DateTimeOffset CapturedAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>All available call and put strikes for the selected expiry.</summary>
    public required IReadOnlyList<OptionStrike> Strikes { get; init; }

    // ── Convenience accessors ───────────────────────────────────────────────
    public IEnumerable<OptionStrike> Calls => Strikes.Where(s => s.OptionType == "CE");
    public IEnumerable<OptionStrike> Puts  => Strikes.Where(s => s.OptionType == "PE");

    /// <summary>ATM strike (closest to current underlying price).</summary>
    public OptionStrike? AtmCall => Calls
        .OrderBy(s => System.Math.Abs((double)(s.StrikePrice - UnderlyingLtp)))
        .FirstOrDefault();

    public OptionStrike? AtmPut => Puts
        .OrderBy(s => System.Math.Abs((double)(s.StrikePrice - UnderlyingLtp)))
        .FirstOrDefault();

    /// <summary>Total Put-Call ratio by volume.</summary>
    public double PcrVolume
    {
        get
        {
            var callVol = Calls.Sum(s => s.Volume);
            return callVol == 0 ? 0 : Puts.Sum(s => s.Volume) / (double)callVol;
        }
    }
}
