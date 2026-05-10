using GammaEngine.Core.Interfaces;
using GammaEngine.Core.Math;
using GammaEngine.Core.Models;
using Microsoft.Extensions.Logging;

namespace GammaEngine.Strategies;

/// <summary>
/// ══════════════════════════════════════════════════════════════════
///  GAMMA-VELOCITY BREAKOUT STRATEGY  —  Nifty 50 Option Buying
/// ══════════════════════════════════════════════════════════════════
///
/// Entry criteria (ALL three must be true simultaneously):
///
///  1. VOLUME VELOCITY
///     Current option volume > 3σ of the 20-period rolling average.
///     Signals institutional accumulation / liquidity trap.
///
///  2. GAMMA SHIFT
///     Option Gamma > 0.0015
///     Ensures high sensitivity to the underlying's price moves.
///
///  3. OI DECAY
///     Opposing side OI dropped > 10% within the last 5-minute window.
///     CE buy → Put writer OI collapsing = directional commitment.
///
/// Profitability validation:
///     (Δ·v + ½Γ·v²) > |Θ|
///     where v = volume z-score (velocity proxy)
///
/// </summary>
public sealed class GammaVelocityStrategy : IStrategy
{
    // ── Tunable parameters ─────────────────────────────────────────────────
    private const double GammaThreshold      = 0.0015;   // Minimum gamma for entry
    private const double VolumeSigmaLevel    = 3.0;      // 3σ volume spike
    private const double OiDecayThreshold    = -10.0;    // > 10% OI drop on opposing side
    private const int    StatWindowPeriods   = 20;       // Rolling window for StatEngine

    private readonly ILogger<GammaVelocityStrategy> _logger;
    private readonly Dictionary<string, StatEngine> _volStats = new();  // token → stat engine
    private readonly Dictionary<string, long>       _prevOi   = new();  // token → OI 5 min ago
    private DateTimeOffset _lastOiCapture = DateTimeOffset.MinValue;

    public string Name      => "GammaVelocityBreakout";
    public bool   IsEnabled { get; set; } = true;

    public GammaVelocityStrategy(ILogger<GammaVelocityStrategy> logger) =>
        _logger = logger;

    public Task InitialiseAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("[{Strategy}] Initialised. Gamma>{G}, VolumeZ>{S}σ, OI drop>{D}%",
            Name, GammaThreshold, VolumeSigmaLevel, System.Math.Abs(OiDecayThreshold));
        return Task.CompletedTask;
    }

    public IEnumerable<TradeSignal> Evaluate(MarketSnapshot snapshot)
    {
        if (!IsEnabled) yield break;

        // Capture OI baseline every 5 minutes
        if ((snapshot.CapturedAt - _lastOiCapture).TotalMinutes >= 5)
        {
            CaptureOiBaseline(snapshot);
            _lastOiCapture = snapshot.CapturedAt;
        }

        foreach (var strike in snapshot.Strikes)
        {
            var signal = EvaluateStrike(strike, snapshot);
            if (signal is not null)
            {
                _logger.LogInformation(
                    "[{Strategy}] ✅ SIGNAL {Dir} {Type} {Strike} | γ={G:F5} | z={Z:F2}σ | score={S:F4}",
                    Name, signal.Direction, strike.OptionType, strike.StrikePrice,
                    strike.Gamma, GetVolumeZScore(strike), signal.GammaExpansionScore);
                yield return signal;
            }
        }
    }

    private TradeSignal? EvaluateStrike(OptionStrike strike, MarketSnapshot snapshot)
    {
        // ── Gate 1: Gamma Shift ───────────────────────────────────────────
        if (strike.Gamma < GammaThreshold) return null;

        // ── Gate 2: Volume Velocity ───────────────────────────────────────
        var stat = GetOrCreateStat(strike.InstrumentToken);
        stat.Push(strike.Volume);

        double zScore = stat.ZScore(strike.Volume);
        if (zScore < VolumeSigmaLevel) return null;

        // ── Gate 3: OI Decay on Opposing Side ────────────────────────────
        string opposingType = strike.OptionType == "CE" ? "PE" : "CE";
        double avgOiDecay = GetAvgOiDecayForType(snapshot, strike.StrikePrice, opposingType);
        if (avgOiDecay > OiDecayThreshold) return null; // must be < -10%

        // ── Profitability Validation: (Δ·v + ½Γ·v²) > |Θ| ───────────────
        double velocity = zScore; // z-score as velocity proxy
        double expansion = strike.Delta * velocity + 0.5 * strike.Gamma * velocity * velocity;
        double thetaPerSecond = System.Math.Abs(strike.Theta);

        if (expansion <= thetaPerSecond) return null; // time decay not overcome

        return new TradeSignal
        {
            StrategyName         = Name,
            Strike               = strike,
            Direction            = SignalDirection.Buy,
            Strength             = ClassifyStrength(expansion / (thetaPerSecond + 1e-10)),
            GammaExpansionScore  = expansion,
            Rationale            = $"VolumeZ={zScore:F2}σ | OI_decay={avgOiDecay:F1}% | " +
                                   $"Γ={strike.Gamma:F5} | Expansion={expansion:F4} > |Θ|={thetaPerSecond:F6}"
        };
    }

    // ── Helper: rolling volume StatEngine per instrument ─────────────────
    private StatEngine GetOrCreateStat(string token)
    {
        if (!_volStats.TryGetValue(token, out var s))
        {
            s = new StatEngine(StatWindowPeriods);
            _volStats[token] = s;
        }
        return s;
    }

    private double GetVolumeZScore(OptionStrike strike) =>
        _volStats.TryGetValue(strike.InstrumentToken, out var s)
            ? s.ZScore(strike.Volume) : 0;

    // ── Helper: OI baseline capture ──────────────────────────────────────
    private void CaptureOiBaseline(MarketSnapshot snapshot)
    {
        foreach (var s in snapshot.Strikes)
            _prevOi[s.InstrumentToken] = s.OpenInterest;
    }

    private double GetAvgOiDecayForType(MarketSnapshot snapshot, decimal strikePrice, string type)
    {
        // Look at ±2 strikes around target to get a broad opposing-side OI picture
        var candidates = snapshot.Strikes
            .Where(s => s.OptionType == type &&
                        System.Math.Abs((double)(s.StrikePrice - strikePrice)) <= 200)
            .ToList();

        if (candidates.Count == 0) return 0;

        double totalDecay = 0;
        foreach (var s in candidates)
        {
            if (_prevOi.TryGetValue(s.InstrumentToken, out long prev) && prev > 0)
                totalDecay += (s.OpenInterest - prev) / (double)prev * 100.0;
        }
        return totalDecay / candidates.Count;
    }

    private static SignalStrength ClassifyStrength(double ratio) => ratio switch
    {
        < 2.0  => SignalStrength.Weak,
        < 5.0  => SignalStrength.Moderate,
        _      => SignalStrength.Strong
    };
}
