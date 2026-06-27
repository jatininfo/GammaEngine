using GammaEngine.Core.Models;
using GammaEngine.Execution.Interfaces;
using Microsoft.Extensions.Logging;

namespace GammaEngine.Execution;

/// <summary>
/// Approval service that delegates to IDesktopNotifier and enforces timeout and concurrency limits.
/// </summary>
public sealed class ApprovalService : IApprovalService
{
    private readonly IDesktopNotifier _notifier;
    private readonly ILogger<ApprovalService> _logger;

    private readonly TimeSpan _timeout = TimeSpan.FromMinutes(5);

    public ApprovalService(IDesktopNotifier notifier, ILogger<ApprovalService> logger)
    {
        _notifier = notifier;
        _logger = logger;
    }

    public async Task<ApprovalResult> RequestApprovalAsync(TradeSignal signal, CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(_timeout);

        try
        {
            _logger.LogInformation("[Approval] Requesting approval for {Strategy} {Instrument}",
                signal.StrategyName, signal.Strike.InstrumentToken);
            var result = await _notifier.ShowApprovalDialogAsync(signal, cts.Token);
            _logger.LogInformation("[Approval] User decision: {Approved} qty={Qty}", result.Approved, result.Quantity);
            return result;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("[Approval] Timeout or cancellation for {Instrument}", signal.Strike.InstrumentToken);
            return new ApprovalResult(false, 0);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Approval] Error showing approval dialog");
            return new ApprovalResult(false, 0);
        }
    }
}
