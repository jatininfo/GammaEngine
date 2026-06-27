using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using GammaEngine.Core.Models;
using GammaEngine.Desktop.Windows;
using GammaEngine.Execution.Interfaces;
using Microsoft.Extensions.Logging;

namespace GammaEngine.Desktop.Services
{
    /// <summary>
    /// WPF implementation of IDesktopNotifier that marshals approval requests to the UI thread
    /// and displays a native modal dialog.
    /// </summary>
    public sealed class WpfDesktopNotifier : IDesktopNotifier
    {
        private readonly ILogger<WpfDesktopNotifier> _logger;

        public WpfDesktopNotifier(ILogger<WpfDesktopNotifier> logger) => _logger = logger;

        public async Task<ApprovalResult> ShowApprovalDialogAsync(TradeSignal signal, CancellationToken ct = default)
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher == null)
            {
                _logger.LogWarning("No UI dispatcher available; rejecting approval request.");
                return new ApprovalResult(false, 0);
            }

            var tcs = new TaskCompletionSource<ApprovalResult>(TaskCreationOptions.RunContinuationsAsynchronously);

            using (ct.Register(() => tcs.TrySetCanceled()))
            {
                try
                {
                    dispatcher.Invoke(() =>
                    {
                        try
                        {
                            var dialog = new TradeApprovalDialog(signal);
                            var resultTask = dialog.ShowDialogAsync();

                            // Fire-and-forget continuation on UI thread
                            resultTask.ContinueWith(t =>
                            {
                                if (t.IsCompletedSuccessfully)
                                    tcs.TrySetResult(t.Result);
                                else if (t.IsFaulted)
                                    tcs.TrySetException(t.Exception!);
                                else if (t.IsCanceled)
                                    tcs.TrySetCanceled();
                            }, TaskScheduler.FromCurrentSynchronizationContext());
                        }
                        catch (Exception ex)
                        {
                            tcs.TrySetException(ex);
                        }
                    });

                    _logger.LogInformation("[WpfNotifier] Waiting for user approval for {Instrument}",
                        signal.Strike.InstrumentToken);
                    return await tcs.Task;
                }
                catch (OperationCanceledException)
                {
                    _logger.LogWarning("[WpfNotifier] Approval request cancelled");
                    return new ApprovalResult(false, 0);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[WpfNotifier] Error showing approval dialog");
                    return new ApprovalResult(false, 0);
                }
            }
        }
    }
}
