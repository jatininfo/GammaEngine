using System.ComponentModel;
using System.Runtime.CompilerServices;
using GammaEngine.Core.Interfaces;

namespace GammaEngine.Desktop.ViewModels;

public class StrategyItemViewModel : ViewModelBase
{
    private readonly IStrategy _strategy;

    public string Name => _strategy.Name;
    public IStrategy Strategy => _strategy;

    public StrategyItemViewModel(IStrategy strategy)
    {
        _strategy = strategy;
    }

    public bool IsEnabled
    {
        get => _strategy.IsEnabled;
        set
        {
            if (_strategy.IsEnabled == value) return;
            _strategy.IsEnabled = value;
            RaisePropertyChanged();
        }
    }

    private bool _isSelected;
    public bool IsSelected
    {
        get => _isSelected;
        set { SetProperty(ref _isSelected, value); }
    }
}
