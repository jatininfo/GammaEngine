using GammaEngine.Core.Interfaces;
using GammaEngine.Core.Models;
using Microsoft.Extensions.Logging;

namespace GammaEngine.Execution;

/// <summary>
/// Global risk manager with kill-switch and MTM tracking.
///
/// Rules enforced:
///  • Max daily loss = 2% of starting capital → hard kill-switch
///  • Inactivity exit: if no profitable signal for 15 minutes → flatten all
///  • Circuit breaker: 3 consecutive order failures → switch broker
/// </summary>
public sealed class RiskManager
{
    private readonly ILogger<RiskManager> _logger;
    private readonly decimal _startingCapital;
    private readonly decimal _maxDailyLossPct;     // e.g. 0.02 for 2%

    private decimal _sessionMtm;
    private int     _consecutiveFailures;
    private DateTimeOffset _lastTradeTime = DateTimeOffset.UtcNow;

    // Kill-switch: set to true to block all further order routing
    public bool IsKilled { get; private set; }

    public event Action? KillSwitchActivated;
    public event Action? BrokerSwitchRequired;      // fired on 3 consecutive failures
    public event Action? InactivityExitRequired;    // fired after 15-min inactivity

    public RiskManager(decimal startingCapital, decimal maxDailyLossPct,
                       ILogger<RiskManager> logger)
    {
        _startingCapital = startingCapital;
        _maxDailyLossPct = maxDailyLossPct;
        _logger          = logger;
    }

    /// <summary>
    /// Pre-flight check: returns false and blocks order if any risk limit is breached.
    /// Call before every order submission.
    /// </summary>
    public bool Approve(TradeSignal signal)
    {
        if (IsKilled)
        {
            _logger.LogWarning("[Risk] Kill-switch ACTIVE — order rejected for {Token}",
                signal.Strike.InstrumentToken);
            return false;
        }

        CheckInactivity();
        return !IsKilled;
    }

    /// <summary>Updates session MTM; activates kill-switch on max-loss breach.</summary>
    public void UpdateMtm(decimal newMtm)
    {
        _sessionMtm = newMtm;
        decimal lossLimit = _startingCapital * _maxDailyLossPct;

        if (_sessionMtm < -lossLimit)
        {
            _logger.LogCritical(
                "[Risk] ‼️  MAX DAILY LOSS BREACHED: MTM={MTM:C} > limit={Limit:C}. KILL SWITCH ON.",
                _sessionMtm, lossLimit);
            Activate();
        }
    }

    public void RecordOrderSuccess()
    {
        _consecutiveFailures = 0;
        _lastTradeTime = DateTimeOffset.UtcNow;
    }

    public void RecordOrderFailure()
    {
        _consecutiveFailures++;
        _logger.LogWarning("[Risk] Order failure #{N}", _consecutiveFailures);

        if (_consecutiveFailures >= 3)
        {
            _logger.LogError("[Risk] 3 consecutive failures — requesting broker switch.");
            _consecutiveFailures = 0;
            BrokerSwitchRequired?.Invoke();
        }
    }

    private void CheckInactivity()
    {
        if ((DateTimeOffset.UtcNow - _lastTradeTime).TotalMinutes >= 15)
        {
            _logger.LogWarning("[Risk] 15-minute inactivity detected — triggering exit.");
            InactivityExitRequired?.Invoke();
            _lastTradeTime = DateTimeOffset.UtcNow; // reset to avoid repeated triggers
        }
    }

    private void Activate()
    {
        IsKilled = true;
        KillSwitchActivated?.Invoke();
    }

    public void Reset()
    {
        IsKilled = false;
        _sessionMtm = 0;
        _consecutiveFailures = 0;
        _lastTradeTime = DateTimeOffset.UtcNow;
        _logger.LogInformation("[Risk] RiskManager reset for new session.");
    }
}
