using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Collections.ObjectModel;
using GammaEngine.Desktop.Services;
using System.Linq;

namespace GammaEngine.Desktop.ViewModels;

public class MainViewModel : ViewModelBase
{
    public DashboardViewModel Dashboard { get; }
    public TradeViewModel Trade { get; }
    public SignalViewModel Signal { get; }
    public LogViewModel Log { get; }
    public StrategySelectionViewModel StrategySelection { get; }
    public ObservableCollection<ProviderInfo> Providers { get; } = new();

    public ICommand ExitCommand { get; }
    public ICommand ConnectCommand { get; }
    public ICommand DisconnectCommand { get; }

    private string _status = "Trading Status: Idle";
    public string Status { get => _status; set => SetProperty(ref _status, value); }

    private ProviderInfo? _selectedProvider;
    public ProviderInfo? SelectedProvider
    {
        get => _selectedProvider;
        set => SetProperty(ref _selectedProvider, value);
    }

    private string _connectionStatus = "Disconnected";
    public string ConnectionStatus
    {
        get => _connectionStatus;
        set => SetProperty(ref _connectionStatus, value);
    }

    private string _balanceText = "Balance: 0";
    public string BalanceText
    {
        get => _balanceText;
        set => SetProperty(ref _balanceText, value);
    }

    private string _loadText = "Load: 0";
    public string LoadText
    {
        get => _loadText;
        set => SetProperty(ref _loadText, value);
    }

    private string _symbolSearch = string.Empty;
    public string SymbolSearch
    {
        get => _symbolSearch;
        set
        {
            if (SetProperty(ref _symbolSearch, value))
                UpdateSymbolSuggestions(value);
        }
    }

    private List<string> _symbolSuggestions = new();
    public List<string> SymbolSuggestions
    {
        get => _symbolSuggestions;
        set => SetProperty(ref _symbolSuggestions, value);
    }

    private readonly ProviderService _providerService;
    private readonly SecureSettingsStore _settingsStore;

    public MainViewModel(
        DashboardViewModel dashboard,
        TradeViewModel trade,
        SignalViewModel signal,
        LogViewModel log,
        StrategySelectionViewModel strategySelection,
        ProviderService providerService,
        SecureSettingsStore settingsStore)
    {
        Dashboard = dashboard;
        Trade = trade;
        Signal = signal;
        Log = log;
        StrategySelection = strategySelection;
        _providerService = providerService;
        _settingsStore = settingsStore;

        foreach (var provider in _providerService.GetProviders())
            Providers.Add(provider);

        var saved = _settingsStore.Load<AppSettings>();
        if (saved != null)
        {
            SelectedProvider = Providers.FirstOrDefault(p => p.Id == saved.SelectedProviderId) ?? Providers.FirstOrDefault();
            if (saved.DefaultQuantity > 0) Trade.Quantity = saved.DefaultQuantity;
            if (saved.DefaultLimitPrice > 0) Trade.LimitPrice = saved.DefaultLimitPrice;
        }
        else
        {
            SelectedProvider = Providers.FirstOrDefault();
        }

        _providerService.ConnectionChanged += connected =>
        {
            App.Current.Dispatcher.Invoke(() =>
            {
                ConnectionStatus = connected ? "Connected" : "Disconnected";
                BalanceText = $"Balance: {_providerService.Balance:N2}";
                LoadText = $"Load: {_providerService.LoadOrders}";
                Status = connected ? "Trading Status: Ready" : "Trading Status: Disconnected";
            });
        };

        ExitCommand = new RelayCommand(_ => Application.Current.Shutdown());
        ConnectCommand = new RelayCommand(async _ => await ConnectAsync());
        DisconnectCommand = new RelayCommand(async _ => await DisconnectAsync());
    }

    private async Task ConnectAsync()
    {
        if (SelectedProvider == null) return;

        var ok = await _providerService.ConnectAsync(SelectedProvider.Id);
        if (!ok) return;

        // Fetch live positions and orders from broker
        var broker = _providerService.GetCurrentBroker();
        if (broker != null)
        {
            var positions = await broker.GetPositionsAsync();
            var orders = await broker.GetOrdersAsync();

            // Update dashboard with live data
            App.Current.Dispatcher.Invoke(() =>
            {
                Dashboard.RefreshPositions(positions);
                Dashboard.RefreshOrders(orders);
            });
        }

        _settingsStore.Save(new AppSettings
        {
            SelectedProviderId = SelectedProvider.Id,
            DefaultQuantity = Trade.Quantity,
            DefaultLimitPrice = Trade.LimitPrice
        });
    }

    private async Task DisconnectAsync()
    {
        await _providerService.DisconnectAsync();
    }

    private async void UpdateSymbolSuggestions(string search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            SymbolSuggestions = new List<string>();
            return;
        }

        var broker = _providerService.GetCurrentBroker();
        if (broker == null || !broker.IsConnected)
        {
            // Fallback to hardcoded when not connected
            var allSymbols = new[] { "NIFTY50", "BANKNIFTY", "SENSEX", "FINNIFTY", "MIDCPNIFTY", "NIFTYIT", "NIFTYPHARM", "NIFTYPRIVATE" };
            var filtered = allSymbols
                .Where(s => s.Contains(search, StringComparison.OrdinalIgnoreCase))
                .Take(5)
                .ToList();
            SymbolSuggestions = filtered;
            return;
        }

        try
        {
            var instruments = await broker.SearchInstrumentsAsync(search);
            SymbolSuggestions = instruments
                .Take(10)
                .Select(i => i.TradingSymbol)
                .ToList();
        }
        catch
        {
            SymbolSuggestions = new List<string>();
        }
    }
}
