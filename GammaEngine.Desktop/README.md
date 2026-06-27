# GammaEngine.Desktop — WPF Trading Application

## Overview
GammaEngine.Desktop is a native WPF application that runs the GammaEngine trading pipeline and provides a user-friendly desktop interface with modal approval dialogs for each trade signal.

## Features
- **Native Modal Approvals**: Displays a Windows modal dialog when a strategy generates a trade signal, requesting user approval before placing an order.
- **Integrated Trading Engine**: Runs the entire trading pipeline (broker connection, strategies, risk management, order execution) on a background thread.
- **UI Thread Safety**: Properly marshals async approval requests from the background trading thread to the WPF UI thread using `Dispatcher.Invoke`.
- **Professional Dashboard Layout**: Provider-first workflow, strategy deployment panel, active strategy dashboard, and a bottom expandable log viewer.
- **Signal Action Flow**: Every signal supports **OK**, **Cancel**, and **Order** actions. **Order** opens a prefilled order confirmation window.
- **Persistent Settings**: Selected provider and default order parameters are stored securely using DPAPI-backed local settings.

## Architecture

### App.xaml / App.xaml.cs
- WPF Application root
- Sets up Dependency Injection (DI) with all required services
- Registers `WpfDesktopNotifier` (replaces the console fallback)
- Instantiates `MainWindow` and passes the DI container

### MainWindow.xaml / MainWindow.xaml.cs
- Main trading dashboard window
- Provider connection bar (provider selection, connect/disconnect, connection status, load, balance)
- Strategy multi-select deployment pane
- Dashboard for active strategies, open orders, positions
- Bottom docked expandable/collapsible color-coded log viewer

### TradeApprovalDialog.xaml / TradeApprovalDialog.xaml.cs
- Modal dialog that displays signal details:
  - Strategy name
  - Instrument, option type, strike price
  - LTP and suggested limit price
  - Signal strength and rationale
- User inputs quantity and clicks "Approve" or "Reject"
- Returns `ApprovalResult` asynchronously

### WpfDesktopNotifier.cs
- Implements `IDesktopNotifier`
- Marshals `ShowApprovalDialogAsync` to the UI thread via `Dispatcher.Invoke`
- Shows `TradeApprovalDialog` and awaits user decision
- Returns `ApprovalResult` to the approval service

### New Desktop Services
- `ProviderService`: provider list, connect/disconnect state, balance/load model
- `StrategyDeploymentService`: enables selected strategies and starts/stops controller
- `OrderService`: order placement facade used by trade and signal flows
- `SecureSettingsStore`: DPAPI-based encrypted local settings persistence (`%APPDATA%/GammaEngine/settings.json`)
- `Themes/MaterialLike.xaml`: centralized color/font/style resources

## Building and Running

### Prerequisites
- Visual Studio 2022+ (or VS Code + .NET 9 CLI)
- .NET 9 SDK with WPF support

### Steps
1. Open `GammaEngine.sln` in Visual Studio
2. If `GammaEngine.Desktop` is not visible in Solution Explorer:
   - Right-click the solution → Add → Existing Project
   - Navigate to `GammaEngine.Desktop/GammaEngine.Desktop.csproj`
3. Set `GammaEngine.Desktop` as the startup project
4. Set environment variables for broker credentials (e.g., `DHAN_API_KEY`, `CAPITAL`, etc.)
5. Press F5 to run

### Console Output
Logs are printed to the console (via `Microsoft.Extensions.Logging.Console`). The main window will show "Trading Status: Running..." once the engine starts.

## Extending the UI

### Add a Log Viewer
In `MainWindow.xaml.cs`, listen to ILogger events and append to `LogListBox`:
```csharp
services.AddSingleton<ILogger>(sp => 
	new ListBoxLogger(LogListBox, sp.GetRequiredService<ILogger>()));
```

### Add Order History Display
Create a new `OrderHistoryWindow` and bind it to a list of executed orders from `SmartRouter`.

### Add Live P&L Dashboard
Subscribe to `RiskManager.MtmUpdated` events and update a P&L label in real-time.

## Thread Safety
- **Background Thread**: Trading engine runs on a background thread (spawned in `MainWindow_Loaded`).
- **UI Thread**: `WpfDesktopNotifier.ShowApprovalDialogAsync` uses `Dispatcher.Invoke` to safely marshal the modal to the UI thread.
- **Async/Await**: `ApprovalService` awaits the result from the notifier, properly bridging async code with the synchronous UI thread.

## Known Limitations
- WPF is Windows-only. For cross-platform support, consider Avalonia or MAUI.
- Modal dialogs are modal; only one approval can be shown at a time. To show multiple approvals concurrently, use a non-modal window or a queue.
- Console window is still visible in the background (set as `UseConsole=false` in csproj if needed).

## Troubleshooting

### "No UI dispatcher available"
- The WPF Application is not running. Ensure `MainWindow` is instantiated before trading signals are generated.

### Modal doesn't appear
- Check if the trading runner is actually generating signals. Enable verbose logging to see signal evaluation.
- Ensure `ApprovalService.RequestApprovalAsync` is being called (check logs in `SignalApprovalCoordinator`).

### Application crashes with "Must be called from UI thread"
- There's a thread marshalling issue. Check that all WPF element access is on the Dispatcher thread.

## Future Improvements
- Replace DesktopModalNotifier (console fallback) in the console app with a proper UI-agnostic approval service.
- Add configuration UI for strategy parameters (enable/disable, thresholds).
- Add a trade execution history viewer.
- Implement a live chart of market data and signal generation.
- Add push notifications or email alerts for trade approvals/executions.
