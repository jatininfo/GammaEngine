using System.Windows;
using System.Windows.Input;
using GammaEngine.Desktop.ViewModels;
using GammaEngine.Desktop.Services;
using GammaEngine.Core.Interfaces;

namespace GammaEngine.Desktop.Windows
{
    public partial class MainWindow : Window
    {
        private readonly StrategyDeploymentService _deploymentService;
        private readonly ProviderService _providerService;

        public MainWindow(MainViewModel vm, StrategyDeploymentService deploymentService, ProviderService providerService)
        {
            InitializeComponent();
            DataContext = vm;
            _deploymentService = deploymentService;
            _providerService = providerService;

            this.Loaded += MainWindow_Loaded;
            this.Closing += MainWindow_Closing;
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // UI initialization completed
            var vm = DataContext as MainViewModel;
            vm!.Status = "Trading Status: Select provider and connect";
        }

        private async void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            // Stop all active strategies
            var vm = DataContext as MainViewModel;
            if (vm?.StrategySelection != null)
            {
                var activeStrategies = vm.StrategySelection.Strategies
                    .Where(s => s.IsSelected)
                    .Select(s => s.Strategy)
                    .ToArray();

                if (activeStrategies.Length > 0)
                {
                    await _deploymentService.StopAsync(activeStrategies);
                }
            }

            // Disconnect provider
            if (_providerService.IsConnected)
            {
                await _providerService.DisconnectAsync();
            }
        }

        private void Symbol_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement element && element.DataContext is string symbol)
            {
                var vm = DataContext as MainViewModel;
                if (vm != null)
                {
                    vm.SymbolSearch = symbol;
                    vm.Trade.Symbol = symbol;
                }
            }
        }
    }
}
