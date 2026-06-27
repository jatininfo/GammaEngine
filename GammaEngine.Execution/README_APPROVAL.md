Approval flow and desktop notifier
================================

This folder contains a lightweight ApprovalService used to present trade signals to the user for explicit approval before routing orders.

How it works
- IApprovalService.RequestApprovalAsync delegates to an IDesktopNotifier which should present a native modal in the UI application (WPF/WinForms).
- If the UI is not available, DesktopModalNotifier provides a console fallback for development/testing.
- ApprovalService enforces a default timeout of 5 minutes and returns a reject result on timeout.
- SignalApprovalCoordinator accepts TradeSignals, requests approval for each, and forwards approved signals to SmartRouter.RouteAsync with the user-specified quantity.

Integration
- Register IDesktopNotifier and IApprovalService in DI. Program.cs registers DesktopModalNotifier and ApprovalService by default.
- The UI app should replace DesktopModalNotifier with a platform-specific implementation that shows a native modal and returns ApprovalResult.

Configuration
- Timeout and concurrency limits are currently constants in ApprovalService and SignalApprovalCoordinator. Extract to configuration if needed.
