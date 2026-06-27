using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GammaEngine.Infrastructure.Brokers.Dhan;

// Converters to tolerate numbers that sometimes arrive as strings in Dhan responses.
internal sealed class StringOrNumberIntConverter : JsonConverter<int>
{
    public override int Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            var s = reader.GetString();
            if (int.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var v)) return v;
            if (double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var dv)) return (int)dv;
            throw new JsonException($"Cannot convert value '{s}' to int.");
        }

        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out var iv))
            return iv;

        if (reader.TokenType == JsonTokenType.Null)
            return 0;

        throw new JsonException($"Unexpected token parsing int: {reader.TokenType}");
    }

    public override void Write(Utf8JsonWriter writer, int value, JsonSerializerOptions options)
        => writer.WriteNumberValue(value);
}

internal sealed class StringOrNumberDecimalConverter : JsonConverter<decimal>
{
    public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            var s = reader.GetString();
            if (decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var v)) return v;
            if (double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var dv)) return (decimal)dv;
            throw new JsonException($"Cannot convert value '{s}' to decimal.");
        }

        if (reader.TokenType == JsonTokenType.Number && reader.TryGetDecimal(out var dec))
            return dec;

        if (reader.TokenType == JsonTokenType.Null)
            return 0m;

        throw new JsonException($"Unexpected token parsing decimal: {reader.TokenType}");
    }

    public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options)
        => writer.WriteNumberValue(value);
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ExpRequest))]
[JsonSerializable(typeof(OptionChainRequest))]
[JsonSerializable(typeof(OptionChainResponse))]
[JsonSerializable(typeof(OptionChainData))]
[JsonSerializable(typeof(OptionStrikePair))]
[JsonSerializable(typeof(OptionDetails))]
[JsonSerializable(typeof(OptionGreeks))]
[JsonSerializable(typeof(MarketData))]
[JsonSerializable(typeof(ExpiryDateResponse))]
[JsonSerializable(typeof(QuoteResponse))]
[JsonSerializable(typeof(QuoteRequest))]
[JsonSerializable(typeof(QuoteData))]
[JsonSerializable(typeof(PlaceOrderRequest))]
[JsonSerializable(typeof(PlaceOrderResponse))]
[JsonSerializable(typeof(FundLimitResponse))]
[JsonSerializable(typeof(FundLimitData))]
[JsonSerializable(typeof(PositionsResponse))]
[JsonSerializable(typeof(Position))]
[JsonSerializable(typeof(Position[]))]
[JsonSerializable(typeof(OrderBookResponse))]
[JsonSerializable(typeof(OrderBookData))]
[JsonSerializable(typeof(System.Collections.Generic.Dictionary<string,int[]>))]
[JsonSerializable(typeof(System.Collections.Generic.List<Instrument>))]
[JsonSerializable(typeof(Instrument))]
[JsonSerializable(typeof(HistoricalOhlcRequest))]
[JsonSerializable(typeof(HistoricalOhlcResponse))]
public partial class DhanJsonContext : JsonSerializerContext { }

public sealed class ExpRequest
{
    [JsonPropertyName("underlyingScrip")]
    public int UnderlyingScrip { get; set; }

    [JsonPropertyName("underlyingSeg")]
    public string UnderlyingSeg { get; set; } = default!;
}

public sealed class OptionChainRequest
{
    [JsonPropertyName("underlyingScrip")]
    public int UnderlyingScrip { get; set; }

    [JsonPropertyName("underlyingSeg")]
    public string UnderlyingSeg { get; set; } = default!;

    [JsonPropertyName("expiry")]
    public string ExpiryDate { get; set; } = default!;
}

public sealed class OptionChainResponse
{
    [JsonPropertyName("status")]
    public string Status { get; set; } = default!;

    [JsonPropertyName("data")]
    public OptionChainData Data { get; set; } = default!;
}

public sealed class OptionChainData
{
    [JsonPropertyName("last_price")]
    public decimal UnderlyingLtp { get; set; }

    [JsonPropertyName("oc")]
    public Dictionary<string, OptionStrikePair>? OptionChainByStrikePrice { get; set; }
}

public sealed class OptionStrikePair
{
    [JsonPropertyName("ce")]
    public OptionDetails? CallOption { get; set; }

    [JsonPropertyName("pe")]
    public OptionDetails? PutOption { get; set; }
}

public sealed class OptionDetails
{
    [JsonPropertyName("security_id")]
    public int SecurityId { get; set; }

    [JsonPropertyName("average_price")]
    public decimal AveragePrice { get; set; }

    [JsonPropertyName("implied_volatility")]
    public double ImpliedVolatility { get; set; }

    [JsonPropertyName("last_price")]
    public decimal LastPrice { get; set; }

    [JsonPropertyName("oi")]
    public long OpenInterest { get; set; }

    [JsonPropertyName("previous_close_price")]
    public decimal PreviousClosePrice { get; set; }

    [JsonPropertyName("previous_oi")]
    public long PreviousOpenInterest { get; set; }

    [JsonPropertyName("previous_volume")]
    public long PreviousVolume { get; set; }

    [JsonPropertyName("top_ask_price")]
    public decimal TopAskPrice { get; set; }

    [JsonPropertyName("top_ask_quantity")]
    public long TopAskQuantity { get; set; }

    [JsonPropertyName("top_bid_price")]
    public decimal TopBidPrice { get; set; }

    [JsonPropertyName("top_bid_quantity")]
    public long TopBidQuantity { get; set; }

    [JsonPropertyName("volume")]
    public long Volume { get; set; }

    [JsonPropertyName("greeks")]
    public OptionGreeks Greeks { get; set; } = default!;
}

public sealed class OptionGreeks
{
    [JsonPropertyName("delta")]
    public double Delta { get; set; }

    [JsonPropertyName("gamma")]
    public double Gamma { get; set; }

    [JsonPropertyName("theta")]
    public double Theta { get; set; }

    [JsonPropertyName("vega")]
    public double Vega { get; set; }
}

public sealed class MarketData
{
    [JsonPropertyName("lastPrice")]
    public decimal LastPrice { get; set; }

    [JsonPropertyName("bestBidPrice")]
    public decimal BestBidPrice { get; set; }

    [JsonPropertyName("bestBidQty")]
    public long BestBidQty { get; set; }

    [JsonPropertyName("bestAskPrice")]
    public decimal BestAskPrice { get; set; }

    [JsonPropertyName("bestAskQty")]
    public long BestAskQty { get; set; }

    [JsonPropertyName("volume")]
    public long Volume { get; set; }

    [JsonPropertyName("totalBuyQuantity")]
    public long TotalBuyQuantity { get; set; }

    [JsonPropertyName("totalSellQuantity")]
    public long TotalSellQuantity { get; set; }
}

public sealed class ExpiryDateResponse
{
    [JsonPropertyName("status")]
    public string Status { get; set; } = default!;

    [JsonPropertyName("data")]
    public List<string> Data { get; set; } = default!;
}

public sealed class QuoteResponse
{
    [JsonPropertyName("status")]
    public string Status { get; set; } = default!;

    [JsonPropertyName("data")]
    public QuoteData Data { get; set; } = default!;
}

public sealed class QuoteData
{
    [JsonPropertyName("securityId")]
    public int SecurityId { get; set; }

    // Dhan marketfeed uses snake_case names for quote fields (last_price, high_price, etc.)
    [JsonPropertyName("last_price")]
    public decimal LastPrice { get; set; }

    [JsonPropertyName("high_price")]
    public decimal HighPrice { get; set; }

    [JsonPropertyName("low_price")]
    public decimal LowPrice { get; set; }

    [JsonPropertyName("open_price")]
    public decimal OpenPrice { get; set; }

    [JsonPropertyName("close_price")]
    public decimal ClosePrice { get; set; }

    [JsonPropertyName("volume")]
    public long Volume { get; set; }

    [JsonPropertyName("bid")]
    public decimal Bid { get; set; }

    [JsonPropertyName("ask")]
    public decimal Ask { get; set; }

    [JsonPropertyName("ohlc")]
    public Ohlc? Ohlc { get; set; }
}

public sealed class Ohlc
{
    [JsonPropertyName("open")] public decimal Open { get; set; }
    [JsonPropertyName("close")] public decimal Close { get; set; }
    [JsonPropertyName("high")] public decimal High { get; set; }
    [JsonPropertyName("low")] public decimal Low { get; set; }
}

/// <summary>
/// Request DTO for POST /v2/market-quote/get-quote
/// </summary>
public sealed class QuoteRequest
{
    [JsonPropertyName("securityId")]
    public int SecurityId { get; set; }

    [JsonPropertyName("exchangeSegment")]
    public string ExchangeSegment { get; set; } = default!;
}

public sealed class Instrument
{
    [JsonPropertyName("tradingSymbol")] public string TradingSymbol { get; set; } = default!;
    [JsonPropertyName("symbol")] public string Symbol { get; set; } = default!;
    [JsonPropertyName("securityId")] [JsonConverter(typeof(StringOrNumberIntConverter))] public int SecurityId { get; set; }
    [JsonPropertyName("exchangeSegment")] public string ExchangeSegment { get; set; } = default!;
    [JsonPropertyName("lotSize")] public int LotSize { get; set; }
}

public sealed class HistoricalOhlcRequest
{
    [JsonPropertyName("securityId")] public int SecurityId { get; set; }
    [JsonPropertyName("fromDate")] public string FromDate { get; set; } = default!; // yyyy-MM-dd
    [JsonPropertyName("toDate")] public string ToDate { get; set; } = default!; // yyyy-MM-dd
    [JsonPropertyName("interval")] public string Interval { get; set; } = "1d";
}

public sealed class HistoricalOhlcResponse
{
    [JsonPropertyName("status")] public string Status { get; set; } = default!;
    [JsonPropertyName("data")] public List<OhlcPoint>? Data { get; set; }
}

public sealed class OhlcPoint
{
    [JsonPropertyName("date")] public string Date { get; set; } = default!;
    [JsonPropertyName("open")] public decimal Open { get; set; }
    [JsonPropertyName("high")] public decimal High { get; set; }
    [JsonPropertyName("low")] public decimal Low { get; set; }
    [JsonPropertyName("close")] public decimal Close { get; set; }
    [JsonPropertyName("volume")] public long Volume { get; set; }
}

public sealed class PlaceOrderRequest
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
public sealed class PlaceOrderResponse
{
    [JsonPropertyName("orderId")]
    public string OrderId { get; set; } = default!;

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }
}

/// <summary>Response from GET /v2/fundlimit (per Dhan API).</summary>
public sealed class FundLimitResponse
{
    //[JsonPropertyName("status")]
    //public string Status { get; set; } = default!;

    //[JsonPropertyName("data")]
    //public FundLimitData Data { get; set; } = default!;
}

public sealed class FundLimitData
{
    [JsonPropertyName("availableBalance")]
    public decimal AvailableBalance { get; set; }

    //[JsonPropertyName("usedBalance")]
    //public decimal UsedBalance { get; set; }

    //[JsonPropertyName("totalBalance")]
    //public decimal TotalBalance { get; set; }
}

/// <summary>Response from GET /v2/positions (per Dhan API).</summary>
public sealed class PositionsResponse
{
    [JsonPropertyName("status")]
    public string Status { get; set; } = default!;

    [JsonPropertyName("data")]
    public List<Position>? Data { get; set; }
}

/// <summary>Individual position in the positions response.</summary>
public sealed class Position
{
    [JsonPropertyName("dhanClientId")]
    public string DhanClientId { get; set; } = default!;

    [JsonPropertyName("tradingSymbol")]
    public string TradingSymbol { get; set; } = default!;

    [JsonPropertyName("securityId")]
    public string SecurityId { get; set; } = default!;

    [JsonPropertyName("positionType")]
    public string PositionType { get; set; } = default!;

    [JsonPropertyName("exchangeSegment")]
    public string ExchangeSegment { get; set; } = default!;

    [JsonPropertyName("productType")]
    public string ProductType { get; set; } = default!;

    [JsonPropertyName("buyAvg")]
    public decimal BuyAvg { get; set; }

    [JsonPropertyName("buyQty")]
    public int BuyQty { get; set; }

    [JsonPropertyName("costPrice")]
    public decimal CostPrice { get; set; }

    [JsonPropertyName("sellAvg")]
    public decimal SellAvg { get; set; }

    [JsonPropertyName("sellQty")]
    public int SellQty { get; set; }

    [JsonPropertyName("netQty")]
    public int NetQty { get; set; }

    [JsonPropertyName("realizedProfit")]
    public decimal RealizedProfit { get; set; }

    [JsonPropertyName("unrealizedProfit")]
    public decimal UnrealizedProfit { get; set; }

    [JsonPropertyName("rbiReferenceRate")]
    public decimal RbiReferenceRate { get; set; }

    [JsonPropertyName("multiplier")]
    public int Multiplier { get; set; }

    [JsonPropertyName("carryForwardBuyQty")]
    public int CarryForwardBuyQty { get; set; }

    [JsonPropertyName("carryForwardSellQty")]
    public int CarryForwardSellQty { get; set; }

    [JsonPropertyName("carryForwardBuyValue")]
    public decimal CarryForwardBuyValue { get; set; }

    [JsonPropertyName("carryForwardSellValue")]
    public decimal CarryForwardSellValue { get; set; }

    [JsonPropertyName("dayBuyQty")]
    public int DayBuyQty { get; set; }

    [JsonPropertyName("daySellQty")]
    public int DaySellQty { get; set; }

    [JsonPropertyName("dayBuyValue")]
    public decimal DayBuyValue { get; set; }

    [JsonPropertyName("daySellValue")]
    public decimal DaySellValue { get; set; }

    [JsonPropertyName("drvExpiryDate")]
    public string DrvExpiryDate { get; set; } = default!;

    [JsonPropertyName("drvOptionType")]
    public string DrvOptionType { get; set; } = default!;

    [JsonPropertyName("drvStrikePrice")]
    public decimal DrvStrikePrice { get; set; }

    [JsonPropertyName("crossCurrency")]
    public bool CrossCurrency { get; set; }
}

public sealed class OrderBookResponse
{
    [JsonPropertyName("status")]
    public string Status { get; set; } = default!;

    [JsonPropertyName("data")]
    public List<OrderBookData>? Data { get; set; }
}

public sealed class OrderBookData
{
    [JsonPropertyName("orderId")]
    public string OrderId { get; set; } = default!;

    [JsonPropertyName("securityId")]
    [JsonConverter(typeof(StringOrNumberIntConverter))]
    public int SecurityId { get; set; }

    [JsonPropertyName("orderStatus")]
    public string OrderStatus { get; set; } = default!;

    [JsonPropertyName("quantity")]
    [JsonConverter(typeof(StringOrNumberIntConverter))]
    public int Quantity { get; set; }

    [JsonPropertyName("price")]
    [JsonConverter(typeof(StringOrNumberDecimalConverter))]
    public decimal Price { get; set; }

    [JsonPropertyName("filledQty")]
    [JsonConverter(typeof(StringOrNumberIntConverter))]
    public int FilledQuantity { get; set; }

    [JsonPropertyName("pendingQty")]
    [JsonConverter(typeof(StringOrNumberIntConverter))]
    public int PendingQuantity { get; set; }

    [JsonPropertyName("orderDateTime")]
    public string OrderDateTime { get; set; } = default!;
}

