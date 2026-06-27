using GammaEngine.App;
using GammaEngine.Core.Interfaces;
using GammaEngine.Execution;
using GammaEngine.Execution.Interfaces;
using GammaEngine.Infrastructure.Brokers;
using GammaEngine.Infrastructure.Persistence;
using GammaEngine.Strategies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

// ── Banner ────────────────────────────────────────────────────────────────────
//Console.WriteLine("""
//  ██████╗  █████╗ ███╗   ███╗███╗   ███╗ █████╗ ███████╗███╗   ██╗ ██████╗ ██╗███╗   ██╗███████╗
// ██╔════╝ ██╔══██╗████╗ ████║████╗ ████║██╔══██╗██╔════╝████╗  ██║██╔════╝ ██║████╗  ██║██╔════╝
// ██║  ███╗███████║██╔████╔██║██╔████╔██║███████║█████╗  ██╔██╗ ██║██║  ███╗██║██╔██╗ ██║█████╗  
// ██║   ██║██╔══██║██║╚██╔╝██║██║╚██╔╝██║██╔══██║██╔══╝  ██║╚██╗██║██║   ██║██║██║╚██╗██║██╔══╝  
// ╚██████╔╝██║  ██║██║ ╚═╝ ██║██║ ╚═╝ ██║██║  ██║███████╗██║ ╚████║╚██████╔╝██║██║ ╚████║███████╗
//  ╚═════╝ ╚═╝  ╚═╝╚═╝     ╚═╝╚═╝     ╚═╝╚═╝  ╚═╝╚══════╝╚═╝  ╚═══╝ ╚═════╝ ╚═╝╚═╝  ╚═══╝╚══════╝
//  2026 | Gamma-Velocity Breakout | Nifty 50 Option Buying
//""");

// ── Dependency Injection ──────────────────────────────────────────────────────
var services = new ServiceCollection();

services.AddLogging(b => b
    .AddConsole()
    .SetMinimumLevel(LogLevel.Information));

// Broker factory (reads from env vars — Zero Trust)
services.AddSingleton(sp =>
{
    var lf = sp.GetRequiredService<ILoggerFactory>();
    return new BrokerFactory(lf).RegisterDhan();
});

services.AddSingleton<IBroker>(sp =>
    sp.GetRequiredService<BrokerFactory>().Get("Dhan"));

// Risk management
services.AddSingleton(sp =>
{
    var capital    = decimal.Parse(Environment.GetEnvironmentVariable("CAPITAL") ?? "500000");
    var maxLossPct = decimal.Parse(Environment.GetEnvironmentVariable("MAX_LOSS_PCT") ?? "0.02");
    var logger     = sp.GetRequiredService<ILogger<RiskManager>>();
    return new RiskManager(capital, maxLossPct, logger);
});

// Strategies
services.AddSingleton<IStrategy, GammaVelocityStrategy>();
services.AddSingleton<IStrategy, BBSqueezeRsiStrategy>();
services.AddSingleton<StrategyOrchestrator>();

// Execution
services.AddSingleton(sp =>
{
    var factory = sp.GetRequiredService<BrokerFactory>();
    var brokers = factory.All.Values;   // Dhan + any others registered
    var risk    = sp.GetRequiredService<RiskManager>();
    var logger  = sp.GetRequiredService<ILogger<SmartRouter>>();
    return new SmartRouter(brokers, risk, logger);
});

// Approval / interactive flow
services.AddSingleton<IDesktopNotifier, DesktopModalNotifier>();
services.AddSingleton<IApprovalService, ApprovalService>();
services.AddSingleton<SignalApprovalCoordinator>();

// Tick logger
services.AddSingleton<TickLogger>();

// Main runner
services.AddSingleton<TradingRunner>();

var provider = services.BuildServiceProvider();

// ── Start ─────────────────────────────────────────────────────────────────────

//await DhanApiTestSample.TestAllApisAsync();
using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

await using var runner = provider.GetRequiredService<TradingRunner>();
await runner.RunAsync(cts.Token);
