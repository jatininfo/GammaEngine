using System;
using System.Threading;
using System.Threading.Tasks;
using GammaEngine.App;
using Microsoft.Extensions.Logging;

namespace GammaEngine.Desktop.Services;

public interface ITradingController
{
    bool IsRunning { get; }
    Task StartAsync(CancellationToken ct = default);
    Task StopAsync();
    event Action<bool>? RunningChanged;
}

public class TradingController : ITradingController
{
    private readonly TradingRunner _runner;
    private readonly ILogger<TradingController> _logger;
    private CancellationTokenSource? _cts;
    private Task? _runnerTask;

    public bool IsRunning { get; private set; }

    public event Action<bool>? RunningChanged;

    public TradingController(TradingRunner runner, ILogger<TradingController> logger)
    {
        _runner = runner;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken ct = default)
    {
        if (IsRunning) return;
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        IsRunning = true;
        RunningChanged?.Invoke(true);
        _logger.LogInformation("TradingController starting runner");
        _runnerTask = Task.Run(async () =>
        {
            try
            {
                await _runner.RunAsync(_cts.Token);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Trading runner crashed");
            }
            finally
            {
                IsRunning = false;
                RunningChanged?.Invoke(false);
            }
        });

        // do not await _runnerTask here - let it run in background
        await Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        if (!IsRunning) return;
        _logger.LogInformation("TradingController stopping runner");
        try
        {
            _cts?.Cancel();
            if (_runnerTask != null)
                await _runnerTask.ConfigureAwait(false);
        }
        catch { }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            IsRunning = false;
            RunningChanged?.Invoke(false);
        }
    }
}
