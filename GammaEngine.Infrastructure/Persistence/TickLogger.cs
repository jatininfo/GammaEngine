using System.Collections.Concurrent;
using GammaEngine.Core.Models;
using Microsoft.Extensions.Logging;

namespace GammaEngine.Infrastructure.Persistence;

/// <summary>
/// High-speed asynchronous tick logger.
/// Uses a bounded channel (lock-free) to avoid blocking the reactive pipeline.
/// Writes to QuestDB via ILP (InfluxDB Line Protocol) over TCP for max throughput.
/// Fall-back: CSV append mode when QuestDB is unavailable.
/// </summary>
public sealed class TickLogger : IAsyncDisposable
{
    private readonly ILogger<TickLogger> _logger;
    private readonly System.Threading.Channels.Channel<OptionStrike> _channel;
    private readonly Task _drainTask;
    private readonly CancellationTokenSource _cts = new();

    // QuestDB ILP TCP connection (optional)
    private System.Net.Sockets.TcpClient? _tcp;
    private System.IO.StreamWriter? _ilpWriter;

    // CSV fallback
    private readonly string _csvPath;

    public TickLogger(ILogger<TickLogger> logger)
    {
        _logger  = logger;
        _csvPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GammaEngine", $"ticks_{DateTime.Today:yyyyMMdd}.csv");

        Directory.CreateDirectory(Path.GetDirectoryName(_csvPath)!);

        // Bounded channel: drop oldest on overflow rather than blocking
        _channel = System.Threading.Channels.Channel.CreateBounded<OptionStrike>(
            new System.Threading.Channels.BoundedChannelOptions(10_000)
            {
                FullMode = System.Threading.Channels.BoundedChannelFullMode.DropOldest
            });

        _drainTask = Task.Run(DrainAsync);
        TryConnectQuestDb();
    }

    public bool TryLog(OptionStrike tick) => _channel.Writer.TryWrite(tick);

    private void TryConnectQuestDb()
    {
        try
        {
            var host = Environment.GetEnvironmentVariable("QUESTDB_HOST") ?? "localhost";
            _tcp = new System.Net.Sockets.TcpClient(host, 9009);
            _ilpWriter = new System.IO.StreamWriter(_tcp.GetStream()) { AutoFlush = false };
            _logger.LogInformation("[TickLogger] Connected to QuestDB ILP at {Host}:9009", host);
        }
        catch
        {
            _logger.LogWarning("[TickLogger] QuestDB unavailable — falling back to CSV at {Path}", _csvPath);
        }
    }

    private async Task DrainAsync()
    {
        // Write CSV header
        if (!File.Exists(_csvPath))
            await File.AppendAllTextAsync(_csvPath,
                "timestamp,token,underlying,strike,type,ltp,bid,ask,delta,gamma,theta,vega,iv,volume,oi\n",
                _cts.Token);

        await foreach (var tick in _channel.Reader.ReadAllAsync(_cts.Token))
        {
            try
            {
                if (_ilpWriter != null)
                    await WriteIlpAsync(tick);
                else
                    await WriteCsvAsync(tick);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[TickLogger] Write error for {Token}", tick.InstrumentToken);
            }
        }
    }

    private async Task WriteIlpAsync(OptionStrike t)
    {
        // QuestDB ILP format: table,tag=val field=val timestamp_ns
        long ns = t.Timestamp.ToUnixTimeMilliseconds() * 1_000_000L;
        var line = $"option_ticks,token={t.InstrumentToken},type={t.OptionType} " +
                   $"strike={t.StrikePrice},ltp={t.Ltp},bid={t.Bid},ask={t.Ask}," +
                   $"delta={t.Delta},gamma={t.Gamma},theta={t.Theta},vega={t.Vega}," +
                   $"iv={t.ImpliedVolatility},volume={t.Volume}i,oi={t.OpenInterest}i " +
                   $"{ns}\n";
        await _ilpWriter!.WriteAsync(line);

        // Flush every 100ms instead of per-tick for throughput
        if (t.Timestamp.Millisecond % 100 < 10)
            await _ilpWriter.FlushAsync();
    }

    private async Task WriteCsvAsync(OptionStrike t)
    {
        var row = $"{t.Timestamp:O},{t.InstrumentToken},{t.Underlying},{t.StrikePrice}," +
                  $"{t.OptionType},{t.Ltp},{t.Bid},{t.Ask},{t.Delta:F6},{t.Gamma:F6}," +
                  $"{t.Theta:F8},{t.Vega:F6},{t.ImpliedVolatility:F4},{t.Volume},{t.OpenInterest}\n";
        await File.AppendAllTextAsync(_csvPath, row, _cts.Token);
    }

    public async ValueTask DisposeAsync()
    {
        _channel.Writer.Complete();
        _cts.Cancel();
        try { await _drainTask; } catch { /* already cancelled */ }
        _ilpWriter?.Dispose();
        _tcp?.Dispose();
        _cts.Dispose();
    }
}
