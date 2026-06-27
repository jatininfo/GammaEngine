using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using GammaEngine.Infrastructure.Brokers;
using GammaEngine.Core.Interfaces;

namespace GammaEngine.Desktop.Services
{
    public class ProviderInfo { public string Id { get; set; } = string.Empty; public string Name { get; set; } = string.Empty; }

    public class ProviderService
    {
        private readonly BrokerFactory _factory;
        private readonly ILogger<ProviderService> _logger;
        private IBroker? _currentBroker;

        public event Action<bool>? ConnectionChanged;

        public bool IsConnected { get; private set; }
        public decimal Balance { get; private set; }
        public int LoadOrders { get; private set; }

        public ProviderService(BrokerFactory factory, ILogger<ProviderService> logger)
        {
            _factory = factory;
            _logger = logger;
        }

        public IEnumerable<ProviderInfo> GetProviders()
        {
            foreach (var kv in _factory.All)
                yield return new ProviderInfo { Id = kv.Key, Name = kv.Key };
        }

        public async Task<bool> ConnectAsync(string id)
        {
            try
            {
                _logger.LogInformation("Connecting to provider {Provider}", id);
                _currentBroker = _factory.Get(id);
                if (_currentBroker == null)
                {
                    _logger.LogError("Broker {Provider} not found", id);
                    return false;
                }

                await _currentBroker.ConnectAsync();

                // Fetch available trading balance from fund limits
                var fundLimit = await _currentBroker.GetFundLimitAsync();
                Balance = fundLimit?.AvailableBalance ?? 0m;
                _logger.LogInformation("Connected to {Provider}, Available Balance: {Balance}", id, Balance);

                IsConnected = true;
                LoadOrders = 0;
                ConnectionChanged?.Invoke(true);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to connect to provider {Provider}", id);
                IsConnected = false;
                ConnectionChanged?.Invoke(false);
                return false;
            }
        }

        public async Task DisconnectAsync()
        {
            _logger.LogInformation("Disconnecting provider");
            if (_currentBroker != null)
            {
                try
                {
                    await _currentBroker.DisconnectAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error disconnecting broker");
                }
                _currentBroker = null;
            }
            IsConnected = false;
            Balance = 0m;
            LoadOrders = 0;
            ConnectionChanged?.Invoke(false);
        }

        public void IncrementOrderLoad()
        {
            LoadOrders++;
        }

        public IBroker? GetCurrentBroker() => _currentBroker;
    }
}
