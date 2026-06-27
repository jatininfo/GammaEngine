using System;
using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows;
using GammaEngine.Execution.Interfaces;
using GammaEngine.Desktop.Services;
using GammaEngine.Desktop.Windows;

namespace GammaEngine.Desktop.ViewModels;

public class SignalViewModel : ViewModelBase
{
    public ObservableCollection<SignalEntry> Signals { get; } = new();

    public ICommand OkCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand OrderCommand { get; }

    private readonly Dictionary<string, GammaEngine.Core.Models.TradeSignal> _recent = new();
    private readonly IApprovalService _approval;
    private readonly TradeViewModel _trade;
    private readonly DashboardViewModel _dashboard;
    private readonly SecureSettingsStore _settingsStore;

        public SignalViewModel(
            GammaEngine.Execution.SignalApprovalCoordinator coordinator,
            IApprovalService approval,
            TradeViewModel trade,
            DashboardViewModel dashboard,
            SecureSettingsStore settingsStore)
        {
            _approval = approval;
            _trade = trade;
            _dashboard = dashboard;
            _settingsStore = settingsStore;

            // subscribe to coordinator for live signals
            coordinator.OnSignal += signal =>
            {
                // cache original signal keyed by InstrumentToken
                _recent[signal.Strike.InstrumentToken] = signal;

                App.Current.Dispatcher.Invoke(() =>
                {
                    var entry = new SignalEntry(signal.GeneratedAt.DateTime, signal.StrategyName, signal.Strike.InstrumentToken, signal.Direction.ToString(), signal.Rationale ?? string.Empty);
                    Signals.Add(entry);
                    _dashboard.AddSignal(entry);
                });
            };

            OkCommand = new RelayCommand(async obj => await AcknowledgeAsync(obj as SignalEntry));
            CancelCommand = new RelayCommand(obj => Dismiss(obj as SignalEntry));
            OrderCommand = new RelayCommand(async obj => await OpenOrderAsync(obj as SignalEntry));
        }

        private async Task AcknowledgeAsync(SignalEntry? entry)
        {
            if (entry == null) return;
            var signal = GetOriginalSignal(entry);
            var result = await _approval.RequestApprovalAsync(signal);
            if (result.Approved)
            {
                App.Current.Dispatcher.Invoke(() => Signals.Remove(entry));
                _recent.Remove(entry.Instrument);
            }
        }

        private void Dismiss(SignalEntry? entry)
        {
            if (entry == null) return;
            App.Current.Dispatcher.Invoke(() => Signals.Remove(entry));
            _recent.Remove(entry.Instrument);
        }

        private async Task OpenOrderAsync(SignalEntry? entry)
        {
            if (entry == null) return;

            var defaults = _settingsStore.Load<AppSettings>() ?? new AppSettings();
            var signal = GetOriginalSignal(entry);

            var window = new OrderWindow();
            window.Owner = Application.Current?.MainWindow;
            window.SetDefaults(signal.Strike.InstrumentToken, defaults.DefaultQuantity > 0 ? defaults.DefaultQuantity : 1, signal.SuggestedLimitPrice > 0 ? signal.SuggestedLimitPrice : defaults.DefaultLimitPrice);

            var accepted = window.ShowDialog();
            if (accepted == true)
            {
                _trade.Symbol = window.Instrument;
                _trade.Quantity = window.Quantity;
                _trade.LimitPrice = window.LimitPrice;
                await _trade.PlaceOrderFromSignalAsync();
                App.Current.Dispatcher.Invoke(() => Signals.Remove(entry));
                _recent.Remove(entry.Instrument);
            }
        }

        private GammaEngine.Core.Models.TradeSignal GetOriginalSignal(SignalEntry entry)
        {
            if (_recent.TryGetValue(entry.Instrument, out var original))
                return original;

            return new GammaEngine.Core.Models.TradeSignal
            {
                StrategyName = entry.StrategyName,
                Strike = new GammaEngine.Core.Models.OptionStrike
                {
                    InstrumentToken = entry.Instrument,
                    Underlying = "NIFTY",
                    StrikePrice = 0m,
                    OptionType = "CE",
                    Expiry = DateOnly.FromDateTime(DateTime.Today),
                    Ltp = 0m,
                    Bid = 0m,
                    Ask = 0m,
                    Delta = 0.0,
                    Gamma = 0.0,
                    Theta = 0.0,
                    Vega = 0.0,
                    ImpliedVolatility = 0.0,
                    Volume = 0,
                    OpenInterest = 0,
                    PrevOpenInterest = 0
                },
                Direction = entry.SignalType == "Buy" ? GammaEngine.Core.Models.SignalDirection.Buy : GammaEngine.Core.Models.SignalDirection.Sell,
                Strength = GammaEngine.Core.Models.SignalStrength.Moderate,
                Rationale = entry.Details
            };
        }
}

public record SignalEntry(DateTime Timestamp, string StrategyName, string Instrument, string SignalType, string Details);
