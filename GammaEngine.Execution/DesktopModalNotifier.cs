using GammaEngine.Core.Models;
using GammaEngine.Execution.Interfaces;
using Microsoft.Extensions.Logging;

namespace GammaEngine.Execution;

/// <summary>
/// Minimal desktop notifier with console fallback. The application UI should replace
/// this with a native modal implementation (WPF/WinForms) that prompts the user.
/// For now, this uses console prompts so the developer can test the flow.
/// </summary>
public sealed class DesktopModalNotifier : IDesktopNotifier
{
    private readonly ILogger<DesktopModalNotifier> _logger;

    public DesktopModalNotifier(ILogger<DesktopModalNotifier> logger) => _logger = logger;

    public async Task<ApprovalResult> ShowApprovalDialogAsync(TradeSignal signal, CancellationToken ct = default)
    {
        // Console fallback: show basic info and ask user for Y/N and quantity.
        Console.WriteLine();
        Console.WriteLine("=== Trade Approval ===");
        Console.WriteLine($"Strategy: {signal.StrategyName}");
        Console.WriteLine($"Instrument: {signal.Strike.InstrumentToken} {signal.Strike.OptionType} {signal.Strike.StrikePrice}");
        Console.WriteLine($"LTP: {signal.Strike.Ltp} | Suggested limit: {signal.SuggestedLimitPrice}");
        Console.WriteLine($"Rationale: {signal.Rationale}");
        Console.Write("Approve? (y/n): ");

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var tcs = new TaskCompletionSource<ApprovalResult>(TaskCreationOptions.RunContinuationsAsynchronously);

        _ = Task.Run(() =>
        {
            try
            {
                while (!linked.IsCancellationRequested)
                {
                    var key = Console.ReadLine();
                    if (string.Equals(key, "y", StringComparison.OrdinalIgnoreCase))
                    {
                        Console.Write("Quantity: ");
                        var qLine = Console.ReadLine();
                        if (int.TryParse(qLine, out var q) && q > 0)
                        {
                            tcs.TrySetResult(new ApprovalResult(true, q));
                            return;
                        }
                        Console.WriteLine("Invalid quantity. Try again or cancel.");
                    }
                    else if (string.Equals(key, "n", StringComparison.OrdinalIgnoreCase))
                    {
                        tcs.TrySetResult(new ApprovalResult(false, 0));
                        return;
                    }
                }
                tcs.TrySetCanceled();
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        }, linked.Token);

        using (ct.Register(() => tcs.TrySetCanceled()))
        {
            return await tcs.Task;
        }
    }
}
