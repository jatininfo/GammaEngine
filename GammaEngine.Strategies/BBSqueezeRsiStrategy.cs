using System.Collections.Generic;
using GammaEngine.Core.Interfaces;
using GammaEngine.Core.Math;
using GammaEngine.Core.Models;
using Microsoft.Extensions.Logging;

namespace GammaEngine.Strategies;

/// <summary>
/// BB Squeeze + RSI + MACD option-buy strategy.
/// Implements the "Best Setup Combination" framework: require at least 3 of 5 signals
/// (BB breakout, RSI>50, MACD histogram positive, Price>VWAP, OI wall broken).
/// Applies capital-protection rules: no buys in last 30 min of expiry day, ATM or 1-strike OTM only,
/// evaluate on 15-min snapshot alignment, skip when VIX > 20 if provided in snapshot.
/// </summary>
public sealed class BBSqueezeRsiStrategy : IStrategy
{
    private const int BbWindow = 20;
    private const double BbMultiplier = 1.5; // breakout threshold
    private const int RsiPeriod = 14;
    private const int MacdFast = 12;
    private const int MacdSlow = 26;
    private const int MacdSignal = 9;
    private const double VixThreshold = 20.0;

    private readonly ILogger<BBSqueezeRsiStrategy> _logger;

    // rolling structures keyed by underlying
    private readonly Dictionary<string, StatEngine> _priceStats = new();
    private readonly Dictionary<string, SimpleEma> _emaFast = new();
    private readonly Dictionary<string, SimpleEma> _emaSlow = new();
    private readonly Dictionary<string, SimpleEma> _emaSignal = new();
    private readonly Dictionary<string, Queue<decimal>> _priceHistory = new();

    public string Name => "BBSqueezeRsi";
    public bool IsEnabled { get; set; } = true;

    public BBSqueezeRsiStrategy(ILogger<BBSqueezeRsiStrategy> logger) => _logger = logger;

    public Task InitialiseAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("[{Strategy}] Initialised.", Name);
        return Task.CompletedTask;
    }

    public IEnumerable<TradeSignal> Evaluate(MarketSnapshot snapshot)
    {
        if (!IsEnabled) yield break;

        // Gate: only on 15-min candle closes (tolerance 5s)
        if (snapshot.CapturedAt.Second > 5 || snapshot.CapturedAt.Minute % 15 != 0)
            yield break;

        // Update internal price history for underlying
        var u = snapshot.Underlying;
        var stat = GetOrCreateStat(u);
        stat.Push((double)snapshot.UnderlyingLtp);

        var hist = GetOrCreateHistory(u);
        hist.Enqueue(snapshot.UnderlyingLtp);
        if (hist.Count > 200) hist.Dequeue();

        // Update EMAs for MACD
        var fast = GetOrCreateEmaFast(u);
        var slow = GetOrCreateEmaSlow(u);
        var macdSignal = GetOrCreateEmaSignal(u);
        double ltp = (double)snapshot.UnderlyingLtp;
        fast.Update(ltp);
        slow.Update(ltp);
        double macd = fast.Current - slow.Current;
        macdSignal.Update(macd);
        double macdHist = macd - macdSignal.Current;

        foreach (var strike in snapshot.Strikes)
        {
            // Capital protection: no buys in last 30 min of expiry day
            var expiryDateTime = strike.Expiry.ToDateTime(new TimeOnly(15, 30));
            if ((expiryDateTime - snapshot.CapturedAt).TotalMinutes <= 30) continue;

            // Only ATM or 1 strike OTM
            if (!IsWithinOneStrike(snapshot, strike)) continue;

            // Optional: skip when VIX > threshold if snapshot exposes it (not present in current model)
            // If snapshot had a Vix property, we would check here. Since it's not present, we skip this gate.

            int positiveCount = 0;
            var rationale = new List<string>();

            // BB Squeeze breakout on underlying using rolling stat
            if (stat.Count >= BbWindow)
            {
                double mean = stat.Mean;
                double std = stat.StdDev;
                double width = std / (mean + 1e-9);
                bool breakout = snapshot.UnderlyingLtp > (decimal)(mean + BbMultiplier * std);
                if (breakout) { positiveCount++; rationale.Add("BB_breakout"); }
            }

            // RSI > 50
            if (hist.Count >= RsiPeriod)
            {
                double rsi = ComputeRsi(hist);
                if (rsi > 50) { positiveCount++; rationale.Add($"RSI={rsi:F0}"); }
            }

            // MACD histogram positive
            if (Math.Abs(macdHist) > 1e-6 && macdHist > 0) { positiveCount++; rationale.Add($"MACD_hist={macdHist:F3}"); }

            // Price > VWAP — we don't have ticks/volume for underlying in MarketSnapshot, skip this check

            // OI wall broken on opposing side: check ±2 strikes average OI change on opposing type
            string opposingType = strike.OptionType == "CE" ? "PE" : "CE";
            double oppOiAvgChange = GetOpposingOiChange(snapshot, strike.StrikePrice, opposingType);
            if (oppOiAvgChange < -10.0) { positiveCount++; rationale.Add($"OppOI_drop={oppOiAvgChange:F1}%"); }

            if (positiveCount >= 3)
            {
                yield return new TradeSignal
                {
                    StrategyName = Name,
                    Strike = strike,
                    Direction = SignalDirection.Buy,
                    Strength = SignalStrength.Moderate,
                    GammaExpansionScore = strike.Gamma, // heuristic
                    Rationale = string.Join(" | ", rationale)
                };
            }
        }
    }

    // Helpers
    private StatEngine GetOrCreateStat(string u)
    {
        if (!_priceStats.TryGetValue(u, out var s))
        {
            s = new StatEngine(BbWindow);
            _priceStats[u] = s;
        }
        return s;
    }

    private Queue<decimal> GetOrCreateHistory(string u)
    {
        if (!_priceHistory.TryGetValue(u, out var q))
        {
            q = new Queue<decimal>(200);
            _priceHistory[u] = q;
        }
        return q;
    }

    private SimpleEma GetOrCreateEmaFast(string u)
    {
        if (!_emaFast.TryGetValue(u, out var e))
        {
            e = new SimpleEma(MacdFast);
            _emaFast[u] = e;
        }
        return e;
    }

    private SimpleEma GetOrCreateEmaSlow(string u)
    {
        if (!_emaSlow.TryGetValue(u, out var e))
        {
            e = new SimpleEma(MacdSlow);
            _emaSlow[u] = e;
        }
        return e;
    }

    private SimpleEma GetOrCreateEmaSignal(string u)
    {
        if (!_emaSignal.TryGetValue(u, out var e))
        {
            e = new SimpleEma(MacdSignal);
            _emaSignal[u] = e;
        }
        return e;
    }

    private static double ComputeRsi(Queue<decimal> hist)
    {
        var arr = hist.ToArray();
        int len = arr.Length;
        if (len < RsiPeriod) return 0;
        double gain = 0, loss = 0;
        for (int i = len - RsiPeriod; i < len - 1; i++)
        {
            double diff = (double)(arr[i + 1] - arr[i]);
            if (diff > 0) gain += diff; else loss -= diff;
        }
        if (gain + loss == 0) return 50;
        double rs = gain / (loss == 0 ? 1e-9 : loss);
        return 100.0 - (100.0 / (1.0 + rs));
    }

    private bool IsWithinOneStrike(MarketSnapshot snapshot, OptionStrike strike)
    {
        var strikes = snapshot.Strikes.Select(s => s.StrikePrice).Distinct().OrderBy(p => p).ToArray();
        if (strikes.Length < 2) return true;
        decimal spacing = strikes[1] - strikes[0];
        if (spacing <= 0) spacing = 50m;
        var diff = Math.Abs(strike.StrikePrice - snapshot.UnderlyingLtp);
        return diff <= spacing * 1.5m; // allow ATM or 1 strike OTM
    }

    private double GetOpposingOiChange(MarketSnapshot snapshot, decimal strikePrice, string type)
    {
        var candidates = snapshot.Strikes
            .Where(s => s.OptionType == type && Math.Abs((double)(s.StrikePrice - strikePrice)) <= 200)
            .ToList();
        if (candidates.Count == 0) return 0;
        double total = 0;
        foreach (var s in candidates)
            total += s.OiChangePct;
        return total / candidates.Count;
    }

    // Simple EMA wrapper for MACD
    private sealed class SimpleEma
    {
        private readonly double _alpha;
        private double _current;
        private bool _has;
        public double Current => _has ? _current : 0;
        public SimpleEma(int period)
        {
            _alpha = 2.0 / (period + 1);
        }
        public void Update(double value)
        {
            if (!_has) { _current = value; _has = true; return; }
            _current = _current + _alpha * (value - _current);
        }
    }
}
