using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Microsoft.Extensions.Logging;

namespace GammaEngine.Desktop.Services;

public class UiLogSink
{
    public ObservableCollection<(DateTime Timestamp, string Level, string Message)> Entries { get; } =
        new ObservableCollection<(DateTime, string, string)>();

    public void Write(LogLevel level, string message)
    {
        App.Current.Dispatcher.Invoke(() => Entries.Add((DateTime.UtcNow, level.ToString(), message)));
    }
}

public class UiLoggerProvider : ILoggerProvider
{
    private readonly UiLogSink _sink;

    public UiLoggerProvider(UiLogSink sink) => _sink = sink;

    public ILogger CreateLogger(string categoryName) => new UiLogger(_sink, categoryName);

    public void Dispose() { }
}

internal class UiLogger : ILogger
{
    private readonly UiLogSink _sink;
    private readonly string _category;

    public UiLogger(UiLogSink sink, string category) { _sink = sink; _category = category; }

    IDisposable? ILogger.BeginScope<TState>(TState state) => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        _sink.Write(logLevel, $"[{_category}] {formatter(state, exception)}");
    }
}
