using GammaEngine.Core.Interfaces;
using GammaEngine.Infrastructure.Brokers.Dhan;
using GammaEngine.Infrastructure.Brokers.Zerodha;
using Microsoft.Extensions.Logging;

namespace GammaEngine.Infrastructure.Brokers;

/// <summary>
/// Resolves and manages broker instances at runtime.
/// The SmartRouter uses this factory to switch brokers on circuit-breaker events.
/// </summary>
public sealed class BrokerFactory
{
    private readonly ILoggerFactory _loggers;
    private readonly Dictionary<string, IBroker> _registry = new(StringComparer.OrdinalIgnoreCase);

    public BrokerFactory(ILoggerFactory loggers) => _loggers = loggers;

    /// <summary>Registers a broker from environment variables (Zero Trust pattern).</summary>
    public BrokerFactory RegisterDhan()
    {
        //var token    = Env("DHAN_ACCESS_TOKEN");
        //var clientId = Env("DHAN_CLIENT_ID");
        var token = "eyJ0eXAiOiJKV1QiLCJhbGciOiJIUzUxMiJ9.eyJpc3MiOiJkaGFuIiwicGFydG5lcklkIjoiIiwiZXhwIjoxNzc3ODIzNTE4LCJpYXQiOjE3Nzc3MzcxMTgsInRva2VuQ29uc3VtZXJUeXBlIjoiU0VMRiIsIndlYmhvb2tVcmwiOiIiLCJkaGFuQ2xpZW50SWQiOiIxMTAzNzg4NzgwIn0.c6SRP8m9-k7cUKwnQTCOYrtVyTzEnIG6RBm3qLrca7BSl81n7uQLvx-zElh8BctYxXvOa27WN8nrDv6fq-A95w";
        var clientId = "2605024887";

        var client   = new DhanClient(token, clientId, _loggers.CreateLogger<DhanClient>());
        _registry["Dhan"] = client;
        return this;
    }

    public BrokerFactory RegisterZerodha()
    {
        // Zerodha used only as IDataStreamer (KiteTicker), not IBroker for orders.
        // To place orders via Zerodha, wire up a full KiteConnect REST client here.
        return this;
    }

    /// <summary>Returns the named broker or throws if not registered.</summary>
    public IBroker Get(string name)
    {
        if (_registry.TryGetValue(name, out var broker))
            return broker;
        throw new InvalidOperationException($"Broker '{name}' is not registered.");
    }

    public IReadOnlyDictionary<string, IBroker> All => _registry;

    private static string Env(string key) =>
        Environment.GetEnvironmentVariable(key)
        ?? throw new InvalidOperationException(
            $"Environment variable '{key}' is not set. " +
            $"Store API keys in encrypted env vars — never in source code.");
}
