using System;
using System.Collections.ObjectModel;
using System.Windows.Input;
using GammaEngine.Desktop.Services;

namespace GammaEngine.Desktop.ViewModels;

public class TradeViewModel : ViewModelBase
{
    private string _symbol = string.Empty;
    public string Symbol
    {
        get => _symbol;
        set => SetProperty(ref _symbol, value);
    }

    private int _quantity = 1;
    public int Quantity
    {
        get => _quantity;
        set => SetProperty(ref _quantity, value);
    }

    private decimal _limitPrice;
    public decimal LimitPrice
    {
        get => _limitPrice;
        set => SetProperty(ref _limitPrice, value);
    }

    public ObservableCollection<TradeOrderViewModel> OpenOrders { get; } = new();
    public ICommand PlaceOrderCommand { get; }

    private readonly OrderService _orderService;
    private readonly ProviderService _providerService;

    public TradeViewModel(OrderService orderService, ProviderService providerService)
    {
        _orderService = orderService;
        _providerService = providerService;
        PlaceOrderCommand = new RelayCommand(async _ => await PlaceOrderAsync());
    }

    private async Task PlaceOrderAsync()
    {
        if (string.IsNullOrWhiteSpace(Symbol) || Quantity <= 0) return;
        var placed = await _orderService.PlaceOrderAsync(Symbol, Quantity, LimitPrice);
        _providerService.IncrementOrderLoad();
        OpenOrders.Add(new TradeOrderViewModel(placed.Id, placed.Symbol, placed.Quantity, placed.Price));
    }

    public Task PlaceOrderFromSignalAsync() => PlaceOrderAsync();
}

public record TradeOrderViewModel(string Id, string Symbol, int Quantity, decimal Price);
