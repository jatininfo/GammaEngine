using GammaEngine.Core.Interfaces;
using GammaEngine.Core.Models;
using Microsoft.Extensions.Logging;

namespace GammaEngine.Execution;

/// <summary>
/// Smart Order Router (SOR) — margin-aware, multi-broker execution.
///
/// Routing priority:
///  1. Dhan  — primary data + execution
///  2. Kite  — secondary if Dhan latency > threshold
///  3. Nuvama — tertiary fallback
///
/// On 3 consecutive failures (via RiskManager circuit breaker),
/// automatically demotes the current broker and promotes the next.
/// </summary>
public sealed class SmartRouter
{
    private readonly RiskManager _risk;
    private readonly ILogger<SmartRouter> _logger;
    private readonly List<IBroker> _brokerPriority;
    private int _activeBrokerIndex;

    public IBroker ActiveBroker => _brokerPriority[_activeBrokerIndex];

    public SmartRouter(
        IEnumerable<IBroker> brokers,
        RiskManager risk,
        ILogger<SmartRouter> logger)
    {
        _risk           = risk;
        _logger         = logger;
        _brokerPriority = brokers.ToList();

        // Wire circuit breaker
        _risk.BrokerSwitchRequired += PromoteNextBroker;
        _risk.KillSwitchActivated  += () =>
            _logger.LogCritical("[SmartRouter] Kill-switch received — no further orders.");
    }

    /// <summary>
    /// Routes a trade signal to the active broker after risk approval.
    /// Uses the Slippage Sniper: Limit price = LTP + 0.05.
    /// </summary>
    public async Task<string?> RouteAsync(TradeSignal signal, int quantity,
                                           CancellationToken ct = default)
    {
        if (!_risk.Approve(signal)) return null;

        var order = new OrderRequest
        {
            InstrumentToken = signal.Strike.InstrumentToken,
            Side            = signal.Direction == SignalDirection.Buy ? OrderSide.Buy : OrderSide.Sell,
            Quantity        = quantity,
            OrderType       = OrderType.Limit,
            LimitPrice      = signal.SuggestedLimitPrice,   // LTP ± 0.05 (Slippage Sniper)
            SourceSignal    = signal
        };

        _logger.LogInformation("[SmartRouter] Routing via {Broker}: {Order}",
            ActiveBroker.BrokerName, order);

        try
        {
            var orderId = await ActiveBroker.PlaceOrderAsync(order, ct);
            _risk.RecordOrderSuccess();
            _logger.LogInformation("[SmartRouter] ✅ Order {Id} placed on {Broker}",
                orderId, ActiveBroker.BrokerName);
            return orderId;
        }
        catch (Exception ex)
        {
            _risk.RecordOrderFailure();
            _logger.LogError(ex, "[SmartRouter] ❌ Order failed on {Broker}", ActiveBroker.BrokerName);
            return null;
        }
    }

    private void PromoteNextBroker()
    {
        var old = ActiveBroker.BrokerName;
        _activeBrokerIndex = (_activeBrokerIndex + 1) % _brokerPriority.Count;
        _logger.LogWarning("[SmartRouter] Broker failover: {Old} → {New}",
            old, ActiveBroker.BrokerName);
    }
}
