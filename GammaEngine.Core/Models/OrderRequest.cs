namespace GammaEngine.Core.Models;

public enum OrderType { Market, Limit, StopLimit }
public enum OrderSide  { Buy, Sell }
public enum ProductType { MIS, NRML, CNC }

/// <summary>
/// Routing-ready order schema passed from the SmartRouter to any IBroker.
/// Broker implementations translate this into their own API payload.
/// </summary>
public sealed record OrderRequest
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string InstrumentToken { get; init; }
    public required OrderSide Side { get; init; }
    public required int Quantity { get; init; }
    public required OrderType OrderType { get; init; }
    public ProductType Product { get; init; } = ProductType.MIS;

    /// <summary>Required when OrderType is Limit or StopLimit.</summary>
    public decimal? LimitPrice { get; init; }
    public decimal? StopPrice { get; init; }

    /// <summary>Source signal that triggered this order (for audit logging).</summary>
    public TradeSignal? SourceSignal { get; init; }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    public override string ToString() =>
        $"[{Id:N}] {Side} {Quantity}x {InstrumentToken} @ {OrderType}" +
        (LimitPrice.HasValue ? $" L={LimitPrice}" : "");
}
