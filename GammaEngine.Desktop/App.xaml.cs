using System;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using GammaEngine.Core.Interfaces;
using GammaEngine.Execution;
using GammaEngine.Execution.Interfaces;
using GammaEngine.Infrastructure.Brokers;
using GammaEngine.Strategies;
using GammaEngine.Desktop.Services;
using GammaEngine.Desktop.ViewModels;
using GammaEngine.Desktop.HostedServices;

using GammaEngine.Desktop.Windows;
using GammaEngine.App;

namespace GammaEngine.Desktop
{
    public partial class App : Application
    {
        public IHost? AppHost { get; private set; }

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            Log.Logger = new LoggerConfiguration()
                .WriteTo.File("logs\\gammaengine-.log", rollingInterval: Serilog.RollingInterval.Day)
                .CreateLogger();

            AppHost = Microsoft.Extensions.Hosting.Host.CreateDefaultBuilder()
                .UseSerilog()
                .ConfigureServices((context, services) =>
                {
                    services.AddSingleton<UiLogSink>();
                                        services.AddSingleton<ILoggerProvider>(sp => new UiLoggerProvider(sp.GetRequiredService<UiLogSink>()));
                                        services.AddLogging();

                    // Broker factory and broker
                    services.AddSingleton(sp =>
                    {
                        var lf = sp.GetRequiredService<ILoggerFactory>();
                        return new BrokerFactory(lf).RegisterDhan();
                    });
                    services.AddSingleton<IBroker>(sp => sp.GetRequiredService<BrokerFactory>().Get("Dhan"));

                    // Risk manager
                    services.AddSingleton(sp =>
                    {
                        var capital = decimal.Parse(Environment.GetEnvironmentVariable("CAPITAL") ?? "500000");
                        var maxLossPct = decimal.Parse(Environment.GetEnvironmentVariable("MAX_LOSS_PCT") ?? "0.02");
                        var logger = sp.GetRequiredService<ILogger<RiskManager>>();
                        return new RiskManager(capital, maxLossPct, logger);
                    });

                    // Strategies and orchestrator
                    services.AddSingleton<IStrategy, GammaVelocityStrategy>();
                    services.AddSingleton<IStrategy, BBSqueezeRsiStrategy>();
                    services.AddSingleton<StrategyOrchestrator>();

                    // Execution
                    services.AddSingleton(sp =>
                    {
                        var factory = sp.GetRequiredService<BrokerFactory>();
                        var brokers = factory.All.Values;
                        var risk = sp.GetRequiredService<RiskManager>();
                        var logger = sp.GetRequiredService<ILogger<SmartRouter>>();
                        return new SmartRouter(brokers, risk, logger);
                    });

                    // Approval and notifier
                    services.AddSingleton<IDesktopNotifier, WpfDesktopNotifier>();
                    services.AddSingleton<IApprovalService, ApprovalService>();
                    services.AddSingleton<SignalApprovalCoordinator>();

                    // Application services
                    services.AddSingleton<SecureSettingsStore>();
                    services.AddSingleton<ProviderService>();
                    services.AddSingleton<OrderService>();
                    services.AddSingleton<StrategyDeploymentService>();

                    // UI services and viewmodels
                    services.AddSingleton<MainViewModel>();
                    services.AddSingleton<DashboardViewModel>();
                    services.AddSingleton<TradeViewModel>();
                    services.AddSingleton<SignalViewModel>();
                    services.AddSingleton<LogViewModel>();
                    services.AddSingleton<StrategySelectionViewModel>();

                    services.AddSingleton<MainWindow>();

                    // Trading runner and controller (manual start via UI)
                    services.AddSingleton<TradingRunner>();
                    services.AddSingleton<ITradingController, TradingController>();
                    // TradingHostedService removed - strategies only start when user clicks Deploy
                })
                .Build();

            await AppHost.StartAsync();

            // Show main window from DI
            var main = AppHost.Services.GetRequiredService<MainWindow>();
            main.DataContext = AppHost.Services.GetRequiredService<MainViewModel>();
            main.Show();
        }

        protected override async void OnExit(ExitEventArgs e)
        {
            if (AppHost != null)
            {
                await AppHost.StopAsync(TimeSpan.FromSeconds(5));
                AppHost.Dispose();
            }
            base.OnExit(e);
        }
    }
}
