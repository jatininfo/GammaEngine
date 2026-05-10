using System.Net.Http.Json;
using System.Text.Json;
using System.Text;
using System.Globalization;
using GammaEngine.Core.Interfaces;
using GammaEngine.Core.Models;
using GammaEngine.Infrastructure.Brokers.Dhan;
using Microsoft.Extensions.Logging;

namespace GammaEngine.Infrastructure.Brokers.Dhan;

/// <summary>
/// Dhan HQ broker client.
/// Data source: POST https://api.dhan.co/v2/optionchain
/// Docs: https://dhanhq.co/docs/v2/option-chain/
/// </summary>
public sealed class DhanClient : IBroker, IDisposable
{
    private readonly HttpClient _http;
    private readonly string _clientId;
    private readonly ILogger<DhanClient> _logger;
    private bool _connected;

    public string BrokerName => "Dhan";
    public bool IsConnected => _connected;

    public DhanClient(string accessToken, string clientId, ILogger<DhanClient> logger)
    {
        _clientId = clientId;
        _logger   = logger;
        _http = new HttpClient
        {
            BaseAddress = new Uri("https://api.dhan.co/"),
            Timeout     = TimeSpan.FromSeconds(10)
        };
        _http.DefaultRequestHeaders.Add("access-token", accessToken);
        _http.DefaultRequestHeaders.Add("client-id", clientId);
    }

    public Task ConnectAsync(CancellationToken ct = default)
    {
        _connected = true;
        _logger.LogInformation("[Dhan] Connected (client-id={Id})", _clientId);
        return Task.CompletedTask;
    }

    public Task DisconnectAsync()
    {
        _connected = false;
        return Task.CompletedTask;
    }

    private static string JsonEscape(string s) => JsonEncodedText.Encode(s).ToString();

    /// <summary>
    /// Calls POST /v2/optionchain and returns a MarketSnapshot.
    /// Dhan returns live Greeks (Delta, Gamma, Theta, Vega) + OI + Volume.
    /// </summary>
    public async Task<MarketSnapshot> GetOptionChainAsync(
        string underlying, int expiryDaysOut = 0, CancellationToken ct = default)
    {
        var expiry = GetNearestExpiry(expiryDaysOut);

        _logger.LogDebug("[Dhan] Fetching option chain for {U}, expiry offset={D}",
            underlying, expiryDaysOut);

        // Build an OptionChainRequest object and serialize it for the request.
        var optionRequest = new OptionChainRequest()
        {
            UnderlyingScrip = 13, // 13 = Nifty (hardcoded for now)
            UnderlyingSeg = "IDX_I",
            ExpiryDate = expiry
        };

        try
        {
            // Use source-generated serializer context to support AOT/trim builds
            var json = JsonSerializer.Serialize(optionRequest, DhanJsonContext.Default.OptionChainRequest);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");

            using var response = await _http.PostAsync("v2/optionchain", content, ct);
            if (!response.IsSuccessStatusCode)
            {
                string? body = null;
                try 
                {
                    body = await response.Content.ReadAsStringAsync(ct);
                }
                catch (Exception readEx)
                {
                    _logger.LogWarning(readEx, "[Dhan] Failed to read error response body for {U}", underlying);
                }

                _logger.LogError("[Dhan] Option chain request failed for {U}. StatusCode={Code}. Body={Body}",
                    underlying, response.StatusCode, body);
                throw new InvalidOperationException($"Dhan option chain request failed: {response.StatusCode}");
            }

            var raw = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(raw);

            return DhanMapper.MapToSnapshot(doc, underlying);
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("[Dhan] Option chain request for {U} was canceled.", underlying);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Dhan] Failed to fetch option chain for {U}", underlying);
            throw new InvalidOperationException("Failed to fetch option chain from Dhan", ex);
        }
    }

    public async Task<string> PlaceOrderAsync(OrderRequest order, CancellationToken ct = default)
    {
        // Map to Dhan order schema
        int securityId;
        try
        {
            securityId = int.Parse(order.InstrumentToken);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException($"InstrumentToken '{order.InstrumentToken}' is not a valid security id.");
        }

        var txn = order.Side == OrderSide.Buy ? "BUY" : "SELL";
        var product = order.Product.ToString();
        var orderType = MapOrderType(order.OrderType);
        var price = (order.LimitPrice ?? 0m).ToString(CultureInfo.InvariantCulture);
        var trigger = (order.StopPrice ?? 0m).ToString(CultureInfo.InvariantCulture);

        // Use typed request DTO instead of manual JSON building for source-gen compatibility
        var placeOrderRequest = new PlaceOrderRequest
        {
            DhanClientId = _clientId,
            TransactionType = txn,
            ExchangeSegment = "NSE_FNO",
            ProductType = product,
            OrderType = orderType,
            Validity = "DAY",
            SecurityId = securityId,
            Quantity = order.Quantity,
            Price = decimal.Parse(price),
            TriggerPrice = decimal.Parse(trigger)
        };

        var json = JsonSerializer.Serialize(placeOrderRequest, DhanJsonContext.Default.PlaceOrderRequest);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await _http.PostAsync("v2/orders", content, ct);
        response.EnsureSuccessStatusCode();

        // Use typed response DTO instead of JsonElement
        var orderResponse = await response.Content.ReadFromJsonAsync(DhanJsonContext.Default.PlaceOrderResponse, ct)
            ?? throw new InvalidOperationException("Order response was null");
        
        _logger.LogInformation("[Dhan] Order placed: {OrderId} | {Order}", orderResponse.OrderId, order);
        return orderResponse.OrderId;
    }

    public async Task<bool> CancelOrderAsync(string orderId, CancellationToken ct = default)
    {
        var response = await _http.DeleteAsync($"v2/orders/{orderId}", ct);
        return response.IsSuccessStatusCode;
    }

    public async Task<decimal> GetAvailableMarginAsync(CancellationToken ct = default)
    {
        var response = await _http.GetAsync("v2/fundlimit", ct);
        response.EnsureSuccessStatusCode();
        var fundResponse = await response.Content.ReadFromJsonAsync(DhanJsonContext.Default.FundLimitResponse, ct)
            ?? throw new InvalidOperationException("Fund limit response was null");
        return fundResponse.AvailableBalance;
    }

    public async Task<decimal> GetDayMtmAsync(CancellationToken ct = default)
    {
        var response = await _http.GetAsync("v2/positions", ct);
        response.EnsureSuccessStatusCode();
        var positionsResponse = await response.Content.ReadFromJsonAsync(DhanJsonContext.Default.PositionsResponse, ct)
            ?? throw new InvalidOperationException("Positions response was null");
        
        decimal mtm = 0;
        if (positionsResponse.Data != null)
            foreach (var pos in positionsResponse.Data)
                mtm += pos.UnrealizedProfit;
        return mtm;
    }

    private static string GetNearestExpiry(int daysOut)
    {
        // NSE weekly expiry is every Thursday; find the next one
        var today = DateTime.Today.AddDays(daysOut);
        int daysToThursday = ((int)DayOfWeek.Thursday - (int)today.DayOfWeek + 7) % 7;
        if (daysToThursday == 0) daysToThursday = 7;
        return today.AddDays(daysToThursday).ToString("yyyy-MM-dd");
    }

    private static string MapOrderType(OrderType t) => t switch
    {
        OrderType.Market    => "MARKET",
        OrderType.Limit     => "LIMIT",
        OrderType.StopLimit => "STOP_LOSS",
        _                   => "LIMIT"
    };

    public void Dispose() => _http.Dispose();
}
