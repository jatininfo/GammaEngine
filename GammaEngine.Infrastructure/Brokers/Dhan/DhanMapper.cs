using GammaEngine.Core.Models;

namespace GammaEngine.Infrastructure.Brokers.Dhan;

/// <summary>
/// Maps Dhan API response to GammaEngine.Core domain models.
/// Dhan returns separate callOptions / putOptions arrays with full Greek data.
/// </summary>
internal static class DhanMapper
{
    public static MarketSnapshot MapToSnapshot(OptionChainResponse response, string underlying, string expiry)
    {
        if (response?.Data == null)
            throw new InvalidOperationException("Invalid option chain response");

        var strikes = new List<OptionStrike>();

        if (response.Data.OptionChainByStrikePrice != null)
            strikes.AddRange(ParseStrikesFromDictionary(response.Data.OptionChainByStrikePrice, underlying, expiry));

        return new MarketSnapshot
        {
            Underlying    = underlying,
            UnderlyingLtp = response.Data.UnderlyingLtp,
            CapturedAt    = DateTimeOffset.UtcNow,
            Strikes       = strikes.AsReadOnly()
        };
    }

    private static IEnumerable<OptionStrike> ParseStrikesFromDictionary(
        Dictionary<string, OptionStrikePair> strikesDict, string underlying, string expiry)
    {
        foreach (var kvp in strikesDict)
        {
            var strikePrice = decimal.Parse(kvp.Key);

            // Parse Call Option
            if (kvp.Value.CallOption != null)
            {
                yield return MapToOptionStrike(kvp.Value.CallOption, underlying, strikePrice, "CE", expiry);
            }

            // Parse Put Option
            if (kvp.Value.PutOption != null)
            {
                yield return MapToOptionStrike(kvp.Value.PutOption, underlying, strikePrice, "PE", expiry);
            }
        }
    }

    private static OptionStrike MapToOptionStrike(
        OptionDetails option, string underlying, decimal strikePrice, string optionType, string expiry)
    {
        var greeks = option.Greeks;

        return new OptionStrike
        {
            InstrumentToken = option.SecurityId.ToString(),
            Underlying      = underlying,
            StrikePrice     = strikePrice,
            OptionType      = optionType,
            Expiry          = DateOnly.Parse(expiry), // Property 'Expiry' not found on OptionDetails. Please provide expiry date.
            Ltp             = option.LastPrice,
            Bid             = option.TopBidPrice,
            Ask             = option.TopAskPrice,
            Delta           = greeks.Delta,
            Gamma           = greeks.Gamma,
            Theta           = greeks.Theta / (365 * 24 * 3600), // Keep original conversion, adjust if necessary
            Vega            = greeks.Vega,
            ImpliedVolatility = option.ImpliedVolatility, // Moved from Greeks to OptionDetails
            Volume          = option.Volume,
            OpenInterest    = option.OpenInterest,
            PrevOpenInterest = option.PreviousOpenInterest,
            Timestamp       = DateTimeOffset.UtcNow
        };
    }
}
