using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using GammaEngine.Core.Interfaces;
using GammaEngine.Desktop.Services;

namespace GammaEngine.Desktop.ViewModels;

public class StrategySelectionViewModel : ViewModelBase
{
    public ObservableCollection<StrategyItemViewModel> Strategies { get; } = new();

    public ICommand StartSelectedCommand { get; }

    private readonly StrategyDeploymentService _deploymentService;
    private readonly DashboardViewModel _dashboard;

    public StrategySelectionViewModel(
        IEnumerable<IStrategy> strategies,
        StrategyDeploymentService deploymentService,
        DashboardViewModel dashboard)
    {
        _deploymentService = deploymentService;
        _dashboard = dashboard;

        foreach (var s in strategies)
            Strategies.Add(new StrategyItemViewModel(s));

        StartSelectedCommand = new RelayCommand(async _ =>
        {
            var selected = StartSelected();
            if (selected.Count > 0)
            {
                await _deploymentService.DeployAsync(selected.Select(s => s.Strategy).ToArray());
                _dashboard.RefreshActiveStrategies(Strategies.Where(s => s.IsEnabled).Select(s => s.Name));
            }
        });
    }

    private List<StrategyItemViewModel> StartSelected()
    {
        // Enable selected strategies
        foreach (var item in Strategies.Where(x => x.IsSelected))
            item.IsEnabled = true;

        // Disable unselected
        foreach (var item in Strategies.Where(x => !x.IsSelected))
            item.IsEnabled = false;

        return Strategies.Where(x => x.IsSelected).ToList();
    }
}
