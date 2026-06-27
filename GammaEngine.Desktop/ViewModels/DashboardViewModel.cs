using System.Collections.ObjectModel;
using GammaEngine.Core.Interfaces;
using GammaEngine.Core.Models;

namespace GammaEngine.Desktop.ViewModels;

public class DashboardViewModel : ViewModelBase
{
    public ObservableCollection<string> ActiveStrategies { get; } = new();
    public ObservableCollection<PositionViewModel> Positions { get; } = new();
    public ObservableCollection<OrderViewModel> Orders { get; } = new();
    public ObservableCollection<DashboardSignalViewModel> Signals { get; } = new();

    public DashboardViewModel(IEnumerable<IStrategy> strategies)
    {
        RefreshActiveStrategies(strategies.Where(s => s.IsEnabled).Select(s => s.Name));
    }

    public void RefreshActiveStrategies(IEnumerable<string> strategyNames)
    {
        ActiveStrategies.Clear();
        foreach (var name in strategyNames)
            ActiveStrategies.Add(name);
    }

    public void RefreshPositions(List<BrokerPosition> positions)
    {
        Positions.Clear();
        foreach (var pos in positions)
            Positions.Add(new PositionViewModel(pos.Symbol, pos.Quantity, pos.PnL));
    }

    public void RefreshOrders(List<BrokerOrder> orders)
    {
        Orders.Clear();
        foreach (var ord in orders)
            Orders.Add(new OrderViewModel(ord.OrderId, ord.Symbol, ord.Side, ord.Quantity, ord.Status));
    }

    public void AddSignal(SignalEntry signal)
    {
        Signals.Add(new DashboardSignalViewModel(signal.Timestamp, signal.StrategyName, signal.Instrument, signal.SignalType));
    }
}

public record PositionViewModel(string Symbol, int Quantity, decimal Pnl);
public record OrderViewModel(string OrderId, string Symbol, string Side, int Quantity, string Status);
public record DashboardSignalViewModel(DateTime Timestamp, string StrategyName, string Instrument, string SignalType);
