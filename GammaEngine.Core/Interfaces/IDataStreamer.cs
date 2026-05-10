using GammaEngine.Core.Models;

namespace GammaEngine.Core.Interfaces;

/// <summary>
/// WebSocket tick handler contract.
/// Implementations push real-time ticks as an IObservable stream (Rx.NET).
/// </summary>
public interface IDataStreamer : IAsyncDisposable
{
    /// <summary>Hot observable of live option strikes as ticks arrive.</summary>
    IObservable<OptionStrike> TickStream { get; }

    Task StartAsync(IEnumerable<string> instruments, CancellationToken ct = default);
    Task StopAsync();
}
