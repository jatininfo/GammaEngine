namespace GammaEngine.Core.Models;

/// <summary>
/// Searchable instrument returned from broker symbol lookup.
/// </summary>
public record SearchableInstrument
{
    public string TradingSymbol { get; init; } = string.Empty;
    public string Symbol { get; init; } = string.Empty;
    public int SecurityId { get; init; }
    public string ExchangeSegment { get; init; } = string.Empty;
    public int LotSize { get; init; }
}
