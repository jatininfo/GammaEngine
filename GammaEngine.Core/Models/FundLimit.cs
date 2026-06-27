namespace GammaEngine.Core.Models;

/// <summary>
/// Fund limit data returned from broker containing available trading balance.
/// </summary>
public record FundLimit
{
    public decimal AvailableBalance { get; init; }
    public decimal TotalBalance { get; init; }
    public decimal UsedMargin { get; init; }
}
