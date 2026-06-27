using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using GammaEngine.Core.Interfaces;
using GammaEngine.Core.Models;

namespace GammaEngine.Desktop.Services
{
    public record PlacedOrder(string Id, string Symbol, int Quantity, decimal Price, DateTime Time);

    public class OrderService
    {
        private readonly ILogger<OrderService> _logger;
        private readonly ProviderService _providerService;
        private readonly SecureSettingsStore _settingsStore;
        private int _todayOrderCount = 0;
        private DateTime _lastResetDate = DateTime.Today;

        public OrderService(ILogger<OrderService> logger, ProviderService providerService, SecureSettingsStore settingsStore)
        {
            _logger = logger;
            _providerService = providerService;
            _settingsStore = settingsStore;
        }

        public async Task<PlacedOrder> PlaceOrderAsync(string symbol, int quantity, decimal price)
        {
            // Reset daily counter if date changed
            if (DateTime.Today > _lastResetDate)
            {
                _todayOrderCount = 0;
                _lastResetDate = DateTime.Today;
            }

            var settings = _settingsStore.Load<AppSettings>() ?? new AppSettings();

            // Validate order value limit
            var orderValue = quantity * price;
            if (orderValue > settings.MaxOrderValue)
            {
                _logger.LogWarning("Order rejected: value {Value} exceeds max {Max}", orderValue, settings.MaxOrderValue);
                throw new InvalidOperationException($"Order value ₹{orderValue:N2} exceeds maximum allowed ₹{settings.MaxOrderValue:N2}");
            }

            // Validate order count limit
            if (_todayOrderCount >= settings.MaxOrdersPerDay)
            {
                _logger.LogWarning("Order rejected: daily limit {Max} reached", settings.MaxOrdersPerDay);
                throw new InvalidOperationException($"Maximum daily orders limit ({settings.MaxOrdersPerDay}) reached");
            }

            var broker = _providerService.GetCurrentBroker();
            if (broker == null)
            {
                _logger.LogError("Cannot place order: no broker connected");
                throw new InvalidOperationException("No broker connected");
            }

            _logger.LogInformation("Placing order {Symbol} x{Quantity} @ {Price}", symbol, quantity, price);

            var orderRequest = new OrderRequest
            {
                InstrumentToken = symbol,
                Quantity = quantity,
                LimitPrice = price,
                OrderType = Core.Models.OrderType.Limit,
                Side = Core.Models.OrderSide.Buy
            };

            var orderId = await broker.PlaceOrderAsync(orderRequest);
            _todayOrderCount++;
            _providerService.IncrementOrderLoad();

            var order = new PlacedOrder(orderId, symbol, quantity, price, DateTime.UtcNow);
            _logger.LogInformation("Order placed {Id}, daily count: {Count}", orderId, _todayOrderCount);
            return order;
        }

        public int GetTodayOrderCount() => _todayOrderCount;
    }
}
