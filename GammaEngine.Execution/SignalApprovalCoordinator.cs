using GammaEngine.Core.Models;
using GammaEngine.Execution.Interfaces;
using Microsoft.Extensions.Logging;

namespace GammaEngine.Execution;

/// <summary>
/// Coordinates presenting signals to the user for approval and routing approved orders.
/// </summary>
public sealed class SignalApprovalCoordinator : ISignalBroadcaster
{
    private readonly IApprovalService _approval;
    private readonly SmartRouter _router;
    private readonly ILogger<SignalApprovalCoordinator> _logger;
    private readonly SemaphoreSlim _sem = new(4); // limit concurrent approval dialogs

    public SignalApprovalCoordinator(IApprovalService approval, SmartRouter router, ILogger<SignalApprovalCoordinator> logger)
    {
        _approval = approval;
        _router = router;
        _logger = logger;
    }

    public event Action<TradeSignal>? OnSignal;

    public void Publish(TradeSignal signal)
    {
        // publish to any UI/listeners
        OnSignal?.Invoke(signal);
    }

    public async Task ProcessAndRouteAsync(IEnumerable<TradeSignal> signals, CancellationToken ct = default)
    {
        var tasks = new List<Task>();
        foreach (var s in signals)
        {
            Publish(s);
            await _sem.WaitAsync(ct);
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    var result = await _approval.RequestApprovalAsync(s, ct);
                    if (result.Approved && result.Quantity > 0)
                    {
                        var orderId = await _router.RouteAsync(s, result.Quantity, ct);
                        if (orderId is not null)
                            _logger.LogInformation("[Coordinator] Routed order {Id}", orderId);
                    }
                }
                finally { _sem.Release(); }
            }, ct));
        }

        await Task.WhenAll(tasks);
    }
}
