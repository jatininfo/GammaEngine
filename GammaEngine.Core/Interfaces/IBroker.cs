using GammaEngine.Core.Models;

namespace GammaEngine.Core.Interfaces;

/// <summary>
/// Unified broker contract for Dhan, Kite, Nuvama, and Groww.
/// All broker implementations must satisfy this interface for the SmartRouter.
/// </summary>
public interface IBroker
{
    string BrokerName { get; }
    bool IsConnected { get; }

    /// <summary>Authenticates and initialises the session.</summary>
    Task ConnectAsync(CancellationToken ct = default);

    Task DisconnectAsync();

    /// <summary>Fetches a full option chain snapshot including real-time Greeks.</summary>
    Task<MarketSnapshot> GetOptionChainAsync(string underlying, int expiryDaysOut = 0, CancellationToken ct = default);

    /// <summary>Submits a live order and returns the broker order ID.</summary>
    Task<string> PlaceOrderAsync(OrderRequest order, CancellationToken ct = default);

    /// <summary>Cancels an existing order.</summary>
    Task<bool> CancelOrderAsync(string orderId, CancellationToken ct = default);

    /// <summary>Returns current margin/funds available.</summary>
    Task<decimal> GetAvailableMarginAsync(CancellationToken ct = default);

    /// <summary>Returns live P&L for the session.</summary>
    Task<decimal> GetDayMtmAsync(CancellationToken ct = default);
}
