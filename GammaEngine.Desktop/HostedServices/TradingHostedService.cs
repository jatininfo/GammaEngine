using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using GammaEngine.App;

namespace GammaEngine.Desktop.HostedServices;

public class TradingHostedService : BackgroundService
{
    private readonly TradingRunner _runner;
    private readonly ILogger<TradingHostedService> _logger;

    public TradingHostedService(TradingRunner runner, ILogger<TradingHostedService> logger)
    {
        _runner = runner;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Starting TradingHostedService");
        try
        {
            await _runner.RunAsync(stoppingToken);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _logger.LogError(ex, "TradingHostedService error");
        }
        _logger.LogInformation("TradingHostedService stopped");
    }
}
