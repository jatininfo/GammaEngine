using System.Text.Json;
using GammaEngine.Core.Models;

namespace GammaEngine.Infrastructure.Brokers.Dhan;

/// <summary>
/// Maps Dhan API JSON response to GammaEngine.Core domain models.
/// Dhan returns separate callOptions / putOptions arrays with full Greek data.
/// </summary>
internal static class DhanMapper
{
    public static MarketSnapshot MapToSnapshot(JsonDocument doc, string underlying)
    {
        var root = doc.RootElement;

        decimal underlyingLtp = root.TryGetProperty("last_price", out var lp)
            ? lp.GetDecimal() : 0m;

        var strikes = new List<OptionStrike>();

        if (root.TryGetProperty("data", out var data))
        {
            if (data.TryGetProperty("callOptions", out var calls))
                strikes.AddRange(ParseStrikes(calls, underlying, "CE"));

            if (data.TryGetProperty("putOptions", out var puts))
                strikes.AddRange(ParseStrikes(puts, underlying, "PE"));
        }

        return new MarketSnapshot
        {
            Underlying      = underlying,
            UnderlyingLtp   = underlyingLtp,
            CapturedAt      = DateTimeOffset.UtcNow,
            Strikes         = strikes.AsReadOnly()
        };
    }

    private static IEnumerable<OptionStrike> ParseStrikes(
        JsonElement array, string underlying, string optionType)
    {
        foreach (var item in array.EnumerateArray())
        {
            var mkt  = item.TryGetProperty("market_data", out var m) ? m : item;
            var greeks = item.TryGetProperty("option_greeks", out var g) ? g : item;

            yield return new OptionStrike
            {
                InstrumentToken = item.TryGetProperty("security_id", out var sid)
                    ? sid.GetString()! : string.Empty,
                Underlying    = underlying,
                StrikePrice   = item.TryGetProperty("strike_price", out var sp)
                    ? sp.GetDecimal() : 0m,
                OptionType    = optionType,
                Expiry        = item.TryGetProperty("expiry_date", out var ed)
                    ? DateOnly.Parse(ed.GetString()!) : DateOnly.MinValue,
                Ltp           = GetDecimalOrZero(mkt, "last_price"),
                Bid           = GetDecimalOrZero(mkt, "best_bid_price"),
                Ask           = GetDecimalOrZero(mkt, "best_ask_price"),
                Delta         = GetDoubleOrZero(greeks, "delta"),
                Gamma         = GetDoubleOrZero(greeks, "gamma"),
                Theta         = GetDoubleOrZero(greeks, "theta") / (365 * 24 * 3600),
                Vega          = GetDoubleOrZero(greeks, "vega"),
                ImpliedVolatility = GetDoubleOrZero(greeks, "iv"),
                Volume        = GetLongOrZero(mkt, "volume"),
                OpenInterest  = GetLongOrZero(item, "oi"),
                PrevOpenInterest = GetLongOrZero(item, "prev_oi"),
                Timestamp     = DateTimeOffset.UtcNow
            };
        }
    }

    private static decimal GetDecimalOrZero(JsonElement e, string prop) =>
        e.TryGetProperty(prop, out var v) ? v.GetDecimal() : 0m;

    private static double GetDoubleOrZero(JsonElement e, string prop) =>
        e.TryGetProperty(prop, out var v) ? v.GetDouble() : 0.0;

    private static long GetLongOrZero(JsonElement e, string prop) =>
        e.TryGetProperty(prop, out var v) ? v.GetInt64() : 0L;
}
