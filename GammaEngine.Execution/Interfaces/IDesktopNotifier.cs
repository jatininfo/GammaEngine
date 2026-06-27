using GammaEngine.Core.Models;

namespace GammaEngine.Execution.Interfaces;

/// <summary>
/// Abstraction for presenting a native desktop modal approval dialog.
/// The application UI (WPF/WinForms) should provide a concrete implementation
/// that shows a modal and returns the user's choice and requested quantity.
/// A console fallback may also be provided for headless runs.
/// </summary>
public interface IDesktopNotifier
{
    /// <summary>
    /// Shows an approval dialog for the given signal and awaits user's decision.
    /// </summary>
    Task<ApprovalResult> ShowApprovalDialogAsync(TradeSignal signal, CancellationToken ct = default);
}
