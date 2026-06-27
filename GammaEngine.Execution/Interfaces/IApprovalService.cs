using GammaEngine.Core.Models;

namespace GammaEngine.Execution.Interfaces;

public sealed record ApprovalResult(bool Approved, int Quantity);

public interface IApprovalService
{
    /// <summary>
    /// Requests user approval for a TradeSignal. Returns ApprovalResult with Approved flag and requested Quantity.
    /// </summary>
    Task<ApprovalResult> RequestApprovalAsync(TradeSignal signal, CancellationToken ct = default);
}
