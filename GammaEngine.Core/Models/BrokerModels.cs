namespace GammaEngine.Core.Models;

public record BrokerPosition
{
    public string Symbol { get; init; } = string.Empty;
    public int Quantity { get; init; }
    public decimal AveragePrice { get; init; }
    public decimal LastPrice { get; init; }
    public decimal PnL { get; init; }
    public string Product { get; init; } = string.Empty;
}

public record BrokerOrder
{
    public string OrderId { get; init; } = string.Empty;
    public string Symbol { get; init; } = string.Empty;
    public string Side { get; init; } = string.Empty;
    public int Quantity { get; init; }
    public int FilledQuantity { get; init; }
    public decimal Price { get; init; }
    public string Status { get; init; } = string.Empty;
    public string OrderType { get; init; } = string.Empty;
    public DateTime OrderTime { get; init; }
}

public record BrokerHolding
{
    public string Symbol { get; init; } = string.Empty;
    public int Quantity { get; init; }
    public decimal AveragePrice { get; init; }
    public decimal LastPrice { get; init; }
    public decimal PnL { get; init; }
}