using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using GammaEngine.Desktop.Services;

namespace GammaEngine.Desktop.ViewModels;

public class LogViewModel : ViewModelBase
{
    public ObservableCollection<LogEntry> LogEntries { get; } = new();

    public LogViewModel(UiLogSink sink)
    {
        // populate existing entries
        foreach (var e in sink.Entries)
            LogEntries.Add(new LogEntry(e.Timestamp, e.Level, e.Message));

        // subscribe to new entries
        sink.Entries.CollectionChanged += Entries_CollectionChanged;
    }

    private void Entries_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems == null) return;
        foreach (var ni in e.NewItems)
        {
            var tuple = ((DateTime, string, string))ni;
            LogEntries.Add(new LogEntry(tuple.Item1, tuple.Item2, tuple.Item3));
        }
    }
}

public record LogEntry(DateTime Timestamp, string Level, string Message)
{
    public string Display => $"[{Level}] {Message}";
}
