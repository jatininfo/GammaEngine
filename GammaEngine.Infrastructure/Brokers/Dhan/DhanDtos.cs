using System.Text.Json;
using System.Text.Json.Serialization;

namespace GammaEngine.Infrastructure.Brokers.Dhan;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(OptionChainRequest))]
[JsonSerializable(typeof(PlaceOrderRequest))]
[JsonSerializable(typeof(PlaceOrderResponse))]
[JsonSerializable(typeof(FundLimitResponse))]
[JsonSerializable(typeof(PositionsResponse))]
internal partial class DhanJsonContext : JsonSerializerContext { }

internal sealed class OptionChainRequest
{
    public int UnderlyingScrip { get; set; }
    public string UnderlyingSeg { get; set; } = default!;
    public string ExpiryDate { get; set; } = default!;
}

internal sealed class PlaceOrderRequest
{
    [JsonPropertyName("dhanClientId")]
    public string DhanClientId { get; set; } = default!;

    [JsonPropertyName("transactionType")]
    public string TransactionType { get; set; } = default!;

    [JsonPropertyName("exchangeSegment")]
    public string ExchangeSegment { get; set; } = default!;

    [JsonPropertyName("productType")]
    public string ProductType { get; set; } = default!;

    [JsonPropertyName("orderType")]
    public string OrderType { get; set; } = default!;

    [JsonPropertyName("validity")]
    public string Validity { get; set; } = default!;

    [JsonPropertyName("securityId")]
    public int SecurityId { get; set; }

    [JsonPropertyName("quantity")]
    public int Quantity { get; set; }

    [JsonPropertyName("price")]
    public decimal Price { get; set; }

    [JsonPropertyName("triggerPrice")]
    public decimal TriggerPrice { get; set; }
}

/// <summary>Response from POST /v2/orders or similar order endpoints (per Dhan API).</summary>
internal sealed class PlaceOrderResponse
{
    [JsonPropertyName("orderId")]
    public string OrderId { get; set; } = default!;

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }
}

/// <summary>Response from GET /v2/fundlimit (per Dhan API).</summary>
internal sealed class FundLimitResponse
{
    [JsonPropertyName("availabelBalance")]
    public decimal AvailableBalance { get; set; }

    [JsonPropertyName("usedBalance")]
    public decimal? UsedBalance { get; set; }

    [JsonPropertyName("totalBalance")]
    public decimal? TotalBalance { get; set; }
}

/// <summary>Response from GET /v2/positions (per Dhan API).</summary>
internal sealed class PositionsResponse
{
    [JsonPropertyName("data")]
    public List<Position>? Data { get; set; }
}

/// <summary>Individual position in the positions response.</summary>
internal sealed class Position
{
    [JsonPropertyName("unrealizedProfit")]
    public decimal UnrealizedProfit { get; set; }

    [JsonPropertyName("realizedProfit")]
    public decimal? RealizedProfit { get; set; }

    [JsonPropertyName("qty")]
    public int? Quantity { get; set; }

    [JsonPropertyName("avgPrice")]
    public decimal? AveragePrice { get; set; }
}
