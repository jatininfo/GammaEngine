using GammaEngine.Core.Interfaces;
using GammaEngine.Core.Models;
using GammaEngine.Infrastructure.Brokers.Dhan;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Linq;
using System.Collections.Generic;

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
    private readonly string _accessToken;
    private readonly ILogger<DhanClient> _logger;
    private bool _connected;

    public string BrokerName => "Dhan";
    public bool IsConnected => _connected;

    public DhanClient(string accessToken, string clientId, ILogger<DhanClient> logger)
    {
        _accessToken= accessToken;
        _clientId = clientId;
        _logger = logger;
        _http = new HttpClient
        {
            BaseAddress = new Uri("https://api.dhan.co/"),
            Timeout = TimeSpan.FromSeconds(10)
        };
        _http.DefaultRequestHeaders.Add("access-token", accessToken);
        _http.DefaultRequestHeaders.Add("client-id", clientId);
    }

    /// <summary>
    /// Search instruments using Dhan's instruments endpoint.
    /// Returns a list of matching SearchableInstrument records or empty list.
    /// </summary>
    public async Task<List<SearchableInstrument>> SearchInstrumentsAsync(string query, string? exchangeSegment = null, CancellationToken ct = default)
    {
        var url = string.IsNullOrWhiteSpace(exchangeSegment)
            ? $"v2/instruments?search={Uri.EscapeDataString(query)}"
            : $"v2/instruments?exchangeSegment={Uri.EscapeDataString(exchangeSegment)}&search={Uri.EscapeDataString(query)}";

        try
        {
            _logger.LogDebug("[Dhan] Searching instruments: {Q} (seg={S}) -> {Url}", query, exchangeSegment, url);
            var resp = await _http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode) return new List<SearchableInstrument>();

            var raw = await resp.Content.ReadAsStringAsync(ct);
            // Try to deserialize array or wrapper { data: [...] }
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out var data)) root = data;
            if (root.ValueKind == JsonValueKind.Array)
            {
                var list = JsonSerializer.Deserialize<List<Instrument>>(root.GetRawText(), DhanJsonContext.Default.GetTypeInfo(typeof(List<Instrument>)).Options);
                return list?.Select(i => new SearchableInstrument
                {
                    TradingSymbol = i.TradingSymbol,
                    Symbol = i.Symbol,
                    SecurityId = i.SecurityId,
                    ExchangeSegment = i.ExchangeSegment,
                    LotSize = i.LotSize
                }).ToList() ?? new List<SearchableInstrument>();
            }

            return new List<SearchableInstrument>();
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "[Dhan] Instruments search failed for {Q}", query);
            return new List<SearchableInstrument>();
        }
    }

    /// <summary>
    /// Get historical OHLC for a security using Dhan's historical endpoint (if available).
    /// </summary>
    public async Task<List<OhlcPoint>> GetHistoricalOhlcAsync(int securityId, DateTime from, DateTime to, string interval = "1d", CancellationToken ct = default)
    {
        try
        {
            var req = new HistoricalOhlcRequest { SecurityId = securityId, FromDate = from.ToString("yyyy-MM-dd"), ToDate = to.ToString("yyyy-MM-dd"), Interval = interval };
            var json = JsonSerializer.Serialize(req, DhanJsonContext.Default.HistoricalOhlcRequest);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            var resp = await _http.PostAsync("v2/historical", content, ct);
            if (!resp.IsSuccessStatusCode) return new List<OhlcPoint>();
            var raw = await resp.Content.ReadAsStringAsync(ct);
            var hist = JsonSerializer.Deserialize<HistoricalOhlcResponse>(raw, DhanJsonContext.Default.HistoricalOhlcResponse);
            return hist?.Data ?? new List<OhlcPoint>();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "[Dhan] Historical OHLC request failed for {Id}", securityId);
            return new List<OhlcPoint>();
        }
    }

    /// <summary>
    /// Get fund limits / available margin using v2/fundlimit
    /// </summary>
    public async Task<FundLimit?> GetFundLimitAsync(CancellationToken ct = default)
    {
        try
        {
            var resp = await _http.GetAsync("v2/fundlimit", ct);
            if (!resp.IsSuccessStatusCode) return null;
            var raw = await resp.Content.ReadAsStringAsync(ct);
            // Try to parse { data: {...} }
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out var data))
            {
                var dto = JsonSerializer.Deserialize<FundLimitData>(data.GetRawText(), DhanJsonContext.Default.FundLimitData);
                if (dto != null)
                {
                    return new FundLimit
                    {
                        AvailableBalance = dto.AvailableBalance,
                        TotalBalance = 0m,
                        UsedMargin = 0m
                    };
                }
            }

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "[Dhan] Fund limit request failed");
            return null;
        }
    }

    /// <summary>
    /// Get all open positions from Dhan using v2/positions
    /// </summary>
    public async Task<List<BrokerPosition>> GetPositionsAsync(CancellationToken ct = default)
    {
        try
        {
            var resp = await _http.GetAsync("v2/positions", ct);
            if (!resp.IsSuccessStatusCode) return new List<BrokerPosition>();
            var raw = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out var data))
            {
                var positions = new List<BrokerPosition>();
                foreach (var pos in data.EnumerateArray())
                {
                    var symbol = pos.TryGetProperty("tradingSymbol", out var ts) ? ts.GetString() ?? "" : "";
                    var qty = pos.TryGetProperty("netQty", out var q) ? q.GetInt32() : 0;
                    var avgPrice = pos.TryGetProperty("avgPrice", out var ap) ? ap.GetDecimal() : 0m;
                    var ltp = pos.TryGetProperty("lastPrice", out var lp) ? lp.GetDecimal() : 0m;
                    var pnl = pos.TryGetProperty("realizedProfit", out var rp) ? rp.GetDecimal() : 0m;
                    var product = pos.TryGetProperty("productType", out var pt) ? pt.GetString() ?? "" : "";
                    positions.Add(new BrokerPosition
                    {
                        Symbol = symbol,
                        Quantity = qty,
                        AveragePrice = avgPrice,
                        LastPrice = ltp,
                        PnL = pnl,
                        Product = product
                    });
                }
                return positions;
            }
            return new List<BrokerPosition>();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "[Dhan] Positions request failed");
            return new List<BrokerPosition>();
        }
    }

    /// <summary>
    /// Get all orders from Dhan using v2/orders
    /// </summary>
    public async Task<List<BrokerOrder>> GetOrdersAsync(CancellationToken ct = default)
    {
        try
        {
            var resp = await _http.GetAsync("v2/orders", ct);
            if (!resp.IsSuccessStatusCode) return new List<BrokerOrder>();
            var raw = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out var data))
            {
                var orders = new List<BrokerOrder>();
                foreach (var ord in data.EnumerateArray())
                {
                    var orderId = ord.TryGetProperty("orderId", out var oid) ? oid.GetString() ?? "" : "";
                    var symbol = ord.TryGetProperty("tradingSymbol", out var ts) ? ts.GetString() ?? "" : "";
                    var side = ord.TryGetProperty("transactionType", out var tt) ? tt.GetString() ?? "" : "";
                    var qty = ord.TryGetProperty("quantity", out var q) ? q.GetInt32() : 0;
                    var filled = ord.TryGetProperty("filledQty", out var fq) ? fq.GetInt32() : 0;
                    var price = ord.TryGetProperty("price", out var p) ? p.GetDecimal() : 0m;
                    var status = ord.TryGetProperty("orderStatus", out var os) ? os.GetString() ?? "" : "";
                    var orderType = ord.TryGetProperty("orderType", out var ot) ? ot.GetString() ?? "" : "";
                    var orderTime = ord.TryGetProperty("createTime", out var ct_val) ? ParseDhanDateTime(ct_val.GetString()) : DateTime.UtcNow;
                    orders.Add(new BrokerOrder
                    {
                        OrderId = orderId,
                        Symbol = symbol,
                        Side = side,
                        Quantity = qty,
                        FilledQuantity = filled,
                        Price = price,
                        Status = status,
                        OrderType = orderType,
                        OrderTime = orderTime
                    });
                }
                return orders;
            }
            return new List<BrokerOrder>();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "[Dhan] Orders request failed");
            return new List<BrokerOrder>();
        }
    }

    /// <summary>
    /// Get all holdings from Dhan using v2/holdings
    /// </summary>
    public async Task<List<BrokerHolding>> GetHoldingsAsync(CancellationToken ct = default)
    {
        try
        {
            var resp = await _http.GetAsync("v2/holdings", ct);
            if (!resp.IsSuccessStatusCode) return new List<BrokerHolding>();
            var raw = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out var data))
            {
                var holdings = new List<BrokerHolding>();
                foreach (var hold in data.EnumerateArray())
                {
                    var symbol = hold.TryGetProperty("tradingSymbol", out var ts) ? ts.GetString() ?? "" : "";
                    var qty = hold.TryGetProperty("totalQty", out var q) ? q.GetInt32() : 0;
                    var avgPrice = hold.TryGetProperty("avgCostPrice", out var ap) ? ap.GetDecimal() : 0m;
                    var ltp = hold.TryGetProperty("lastPrice", out var lp) ? lp.GetDecimal() : 0m;
                    var pnl = hold.TryGetProperty("realizedProfit", out var rp) ? rp.GetDecimal() : 0m;
                    holdings.Add(new BrokerHolding
                    {
                        Symbol = symbol,
                        Quantity = qty,
                        AveragePrice = avgPrice,
                        LastPrice = ltp,
                        PnL = pnl
                    });
                }
                return holdings;
            }
            return new List<BrokerHolding>();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "[Dhan] Holdings request failed");
            return new List<BrokerHolding>();
        }
    }

    private static DateTime ParseDhanDateTime(string? dt)
    {
        if (string.IsNullOrWhiteSpace(dt)) return DateTime.UtcNow;
        if (DateTime.TryParse(dt, out var parsed)) return parsed;
        return DateTime.UtcNow;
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
        var expiry = await GetNearestExpiryAsync(expiryDaysOut, ct);

        _logger.LogDebug("[Dhan] Fetching option chain for {U}, expiry={E}", underlying, expiry);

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
                throw new InvalidOperationException($"Dhan option chain request failed: {response.StatusCode}. Response: {body}");
            }

            var raw = await response.Content.ReadAsStringAsync(ct);

            var chainResponse = JsonSerializer.Deserialize(raw, DhanJsonContext.Default.OptionChainResponse)
                ?? throw new InvalidOperationException("Failed to deserialize option chain response");

            return DhanMapper.MapToSnapshot(chainResponse, underlying, expiry);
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

    /// <summary>
    /// Try to find a security id for a given trading symbol by querying Dhan's instruments/search endpoints.
    /// This method is resilient and will attempt a few common instrument endpoints and request patterns
    /// until it finds a matching tradingSymbol -> securityId mapping.
    /// </summary>
    public async Task<int?> FindSecurityIdBySymbolAsync(string tradingSymbol, string exchangeSegment, CancellationToken ct = default)
    {
        // Candidate GET endpoints with common query parameters
        var candidates = new[]
        {
            $"v2/instruments?exchangeSegment={Uri.EscapeDataString(exchangeSegment)}&search={Uri.EscapeDataString(tradingSymbol)}",
            $"v2/instruments?search={Uri.EscapeDataString(tradingSymbol)}",
            $"v2/instruments?query={Uri.EscapeDataString(tradingSymbol)}",
            $"v2/instruments",
            $"v2/search/instruments?query={Uri.EscapeDataString(tradingSymbol)}"
        };

        foreach (var ep in candidates)
        {
            try
            {
                _logger.LogDebug("[Dhan] Trying instruments endpoint: {Ep}", ep);
                using var resp = await _http.GetAsync(ep, ct);
                if (!resp.IsSuccessStatusCode) continue;

                var raw = await resp.Content.ReadAsStringAsync(ct);
                using var doc = JsonDocument.Parse(raw);

                // We expect either an array of instruments, or an object with a 'data' array
                JsonElement root = doc.RootElement;
                if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out var data))
                {
                    root = data;
                }

                if (root.ValueKind == JsonValueKind.Array)
                {
                    foreach (var it in root.EnumerateArray())
                    {
                        if (TryExtractSecurityId(it, tradingSymbol, out var sid)) return sid;
                    }
                }
                else if (root.ValueKind == JsonValueKind.Object)
                {
                    if (TryExtractSecurityId(root, tradingSymbol, out var sid2)) return sid2;
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "[Dhan] Instruments endpoint {Ep} failed", ep);
            }
        }

        return null;
    }

    private static bool TryExtractSecurityId(JsonElement elem, string tradingSymbol, out int securityId)
    {
        securityId = 0;

        // Look for common property names
        string? symbol = null;
        if (elem.TryGetProperty("tradingSymbol", out var ts) && ts.ValueKind == JsonValueKind.String)
            symbol = ts.GetString();
        else if (elem.TryGetProperty("symbol", out var s2) && s2.ValueKind == JsonValueKind.String)
            symbol = s2.GetString();

        if (symbol != null && string.Equals(symbol, tradingSymbol, StringComparison.OrdinalIgnoreCase))
        {
            if (elem.TryGetProperty("securityId", out var sid) && sid.ValueKind == JsonValueKind.Number && sid.TryGetInt32(out var v))
            {
                securityId = v; return true;
            }
            if (elem.TryGetProperty("security_id", out var sid2) && sid2.ValueKind == JsonValueKind.Number && sid2.TryGetInt32(out var v2))
            {
                securityId = v2; return true;
            }
            // Sometimes id is string
            if (elem.TryGetProperty("securityId", out var sid3) && sid3.ValueKind == JsonValueKind.String && int.TryParse(sid3.GetString(), out var v3))
            {
                securityId = v3; return true;
            }
        }

        return false;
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

        try
        {
            var json = JsonSerializer.Serialize(placeOrderRequest, DhanJsonContext.Default.PlaceOrderRequest);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");

            _logger.LogDebug("[Dhan] Placing order: {Order}", order);
            var response = await _http.PostAsync("v2/orders", content, ct);

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(ct);
                _logger.LogError("[Dhan] Order placement failed. StatusCode={Code}. Body={Body}",
                    response.StatusCode, body);
                throw new InvalidOperationException($"Dhan order placement failed: {response.StatusCode}. Response: {body}");
            }

            // Use typed response DTO instead of JsonElement
            var orderResponse = await response.Content.ReadFromJsonAsync(DhanJsonContext.Default.PlaceOrderResponse, ct)
                ?? throw new InvalidOperationException("Order response was null");

            _logger.LogInformation("[Dhan] Order placed: {OrderId} | {Order}", orderResponse.OrderId, order);
            return orderResponse.OrderId;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Dhan] Failed to place order: {Order}", order);
            throw new InvalidOperationException("Failed to place order on Dhan", ex);
        }
    }

    public async Task<bool> CancelOrderAsync(string orderId, CancellationToken ct = default)
    {
        try
        {
            _logger.LogDebug("[Dhan] Canceling order: {OrderId}", orderId);
            var response = await _http.DeleteAsync($"v2/orders/{orderId}", ct);

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(ct);
                _logger.LogError("[Dhan] Order cancellation failed. StatusCode={Code}. Body={Body}",
                    response.StatusCode, body);
                return false;
            }

            _logger.LogInformation("[Dhan] Order canceled: {OrderId}", orderId);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Dhan] Failed to cancel order: {OrderId}", orderId);
            throw new InvalidOperationException($"Failed to cancel order on Dhan", ex);
        }
    }

    public async Task<decimal> GetAvailableMarginAsync(CancellationToken ct = default)
    {
        try
        {
            var response = await _http.GetAsync("v2/fundlimit", ct);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(ct);
                _logger.LogError("[Dhan] Fund limit request failed. StatusCode={Code}. Body={Body}",
                    response.StatusCode, body);
                throw new InvalidOperationException($"Dhan fund limit request failed: {response.StatusCode}");
            }

            var fundResponse = await response.Content.ReadFromJsonAsync(DhanJsonContext.Default.FundLimitData, ct)
                ?? throw new InvalidOperationException("Fund limit response was null");

            _logger.LogDebug("[Dhan] Available margin: {Margin}", fundResponse.AvailableBalance);
            return fundResponse.AvailableBalance;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Dhan] Failed to fetch available margin");
            throw new InvalidOperationException("Failed to fetch available margin from Dhan", ex);
        }
    }

    public async Task<decimal> GetDayMtmAsync(CancellationToken ct = default)
    {
        try
        {
            var response = await _http.GetAsync("v2/positions", ct);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(ct);
                _logger.LogError("[Dhan] Positions request failed. StatusCode={Code}. Body={Body}",
                    response.StatusCode, body);
                throw new InvalidOperationException($"Dhan positions request failed: {response.StatusCode}");
            }
            var x = await response.Content.ReadAsStringAsync(ct);

            // Dhan returns either a wrapper object { status: string, data: [...] } or a raw array of positions.
            // Handle both shapes robustly: try to detect array top-level, otherwise parse wrapper.
            List<Position> positions;
            var trimmed = x.AsSpan().TrimStart();
            if (trimmed.Length > 0 && trimmed[0] == '[')
            {
                var arr = JsonSerializer.Deserialize<Position[]>(x, DhanJsonContext.Default.Options)
                    ?? Array.Empty<Position>();
                positions = arr.ToList();
            }
            else
            {
                var positionsResponse = JsonSerializer.Deserialize<PositionsResponse>(x, DhanJsonContext.Default.Options)
                    ?? throw new InvalidOperationException("Positions response was null");
                positions = positionsResponse.Data ?? new List<Position>();
            }

            decimal mtm = positions.Sum(p => p.UnrealizedProfit);

            _logger.LogDebug("[Dhan] Day MTM: {Mtm}", mtm);
            return mtm;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Dhan] Failed to fetch day MTM");
            throw new InvalidOperationException("Failed to fetch day MTM from Dhan", ex);
        }
    }

    /// <summary>
    /// Gets a quote for a specific security.
    /// Endpoint: POST /v2/market-quote/get-quote
    /// </summary>
    public async Task<QuoteData> GetQuoteAsync(int securityId, string exchangeSegment, CancellationToken ct = default)
    {
        try
        {
            // The public Dhan market-feed uses POST /v2/marketfeed/quote with a payload
            // that maps exchange segment keys to arrays of security ids, e.g.
            // { "NSE_EQ": [11536], "NSE_FNO": [49081,49082] }
            const string route = "v2/marketfeed/quote";

            var key = MapToMarketFeedKey(exchangeSegment);
            _logger.LogDebug("[Dhan] Fetching quote POST {Route} for securityId={Id}, segment={Seg} -> key={Key}", route, securityId, exchangeSegment, key);

            var payload = new Dictionary<string, int[]>
            {
                [key] = new[] { securityId }
            };

            var json = JsonSerializer.Serialize(payload, DhanJsonContext.Default.GetTypeInfo(typeof(System.Collections.Generic.Dictionary<string,int[]>)));
            using var content = new StringContent(json, Encoding.UTF8, "application/json");

            // Ensure per-request headers are present (constructor sets defaults but be explicit)
            using var request = new HttpRequestMessage(HttpMethod.Post, route) { Content = content };
            request.Headers.Add("Accept", "application/json");
            request.Headers.Remove("access-token");
            request.Headers.Add("access-token", _accessToken);
            request.Headers.Remove("client-id");
            request.Headers.Add("client-id", _clientId);

            _logger.LogDebug("[Dhan] Sending POST {Route} with payload: {Payload}", route, json);
            // NOTE: access-token and client-id are sent as headers on the request (set above)
            using var response = await _http.SendAsync(request, ct);
            var raw = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("[Dhan] Quote request failed. StatusCode={Code}. Body={Body}", response.StatusCode, raw);
                throw new InvalidOperationException($"Dhan quote request failed: {response.StatusCode}. Response: {raw}");
            }

            _logger.LogDebug("[Dhan] Quote response body: {Body}", raw);

            // Try to locate the quote for the requested security id in the returned JSON.
            try
            {
                using var doc = JsonDocument.Parse(raw);
                if (TryFindQuoteElement(doc, key, securityId, out var elem))
                {
                    var q = JsonSerializer.Deserialize(elem.GetRawText(), DhanJsonContext.Default.QuoteData);
                    if (q != null)
                    {
                        if (q.SecurityId == 0) q.SecurityId = securityId;
                        return q;
                    }
                }

                // Fallback: try to deserialize top-level wrapper { status, data } -> data may contain the key
                if (doc.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object)
                {
                    if (data.TryGetProperty(key, out var arr) && arr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var it in arr.EnumerateArray())
                        {
                            if (TryMatchSecurityId(it, securityId))
                            {
                                var q2 = JsonSerializer.Deserialize(it.GetRawText(), DhanJsonContext.Default.QuoteData);
                                if (q2 != null)
                                {
                                    if (q2.SecurityId == 0) q2.SecurityId = securityId;
                                    return q2;
                                }
                            }
                        }
                    }
                }
            }
            catch (JsonException jex)
            {
                _logger.LogError(jex, "[Dhan] Failed to parse quote response JSON. Raw body: {Body}", raw);
                throw new InvalidOperationException("Failed to parse quote response from Dhan", jex);
            }

            _logger.LogError("[Dhan] Quote data for securityId={Id} not found in response. Body={Body}", securityId, raw);
            throw new InvalidOperationException("Quote data was not present for the requested security");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Dhan] Failed to fetch quote for securityId={Id}", securityId);
            throw new InvalidOperationException($"Failed to fetch quote from Dhan for security {securityId}", ex);
        }
    }

    /// <summary>
    /// Gets the order book (all open and closed orders).
    /// Endpoint: GET /v2/orders
    /// </summary>
    public async Task<List<OrderBookData>> GetOrderBookAsync(CancellationToken ct = default)
    {
        try
        {
            _logger.LogDebug("[Dhan] Fetching order book");

            var response = await _http.GetAsync("v2/orders", ct);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(ct);
                _logger.LogError("[Dhan] Order book request failed. StatusCode={Code}. Body={Body}",
                    response.StatusCode, body);
                throw new InvalidOperationException($"Dhan order book request failed: {response.StatusCode}");
            }

            var raw = await response.Content.ReadAsStringAsync(ct);
            try
            {
                var trimmed = raw.AsSpan().TrimStart();
                if (trimmed.Length > 0 && trimmed[0] == '[')
                {
                    var arr = JsonSerializer.Deserialize<List<OrderBookData>>(raw, DhanJsonContext.Default.Options)
                        ?? new List<OrderBookData>();
                    return arr;
                }
                else
                {
                    var bookResponse = JsonSerializer.Deserialize<OrderBookResponse>(raw, DhanJsonContext.Default.Options)
                        ?? throw new InvalidOperationException("Order book response was null");
                    return bookResponse.Data ?? new List<OrderBookData>();
                }
            }
            catch (JsonException jex)
            {
                _logger.LogError(jex, "[Dhan] Failed to deserialize order book. Raw body: {Body}", raw);
                throw new InvalidOperationException("Failed to deserialize order book response from Dhan", jex);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Dhan] Failed to fetch order book");
            throw new InvalidOperationException("Failed to fetch order book from Dhan", ex);
        }
    }

    /// <summary>
    /// Gets details of a specific order.
    /// Endpoint: GET /v2/orders/{orderId}
    /// </summary>
    public async Task<OrderBookData> GetOrderDetailsAsync(string orderId, CancellationToken ct = default)
    {
        try
        {
            _logger.LogDebug("[Dhan] Fetching order details for orderId={Id}", orderId);

            var response = await _http.GetAsync($"v2/orders/{orderId}", ct);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(ct);
                _logger.LogError("[Dhan] Order details request failed. StatusCode={Code}. Body={Body}",
                    response.StatusCode, body);
                throw new InvalidOperationException($"Dhan order details request failed: {response.StatusCode}");
            }

            var raw = await response.Content.ReadAsStringAsync(ct);
            using var doc = System.Text.Json.JsonDocument.Parse(raw);
            var root = doc.RootElement;

            if (root.TryGetProperty("data", out var data))
            {
                var order = System.Text.Json.JsonSerializer.Deserialize<OrderBookData>(data.GetRawText(), DhanJsonContext.Default.OrderBookData)
                    ?? throw new InvalidOperationException("Failed to deserialize order data");
                return order;
            }

            throw new InvalidOperationException("No order data in response");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Dhan] Failed to fetch order details for orderId={Id}", orderId);
            throw new InvalidOperationException($"Failed to fetch order details from Dhan", ex);
        }
    }

    /// <summary>
    /// Modifies an existing order.
    /// Endpoint: PUT /v2/orders/{orderId}
    /// </summary>
    public async Task<bool> ModifyOrderAsync(string orderId, decimal newPrice, int newQuantity, CancellationToken ct = default)
    {
        try
        {
            _logger.LogDebug("[Dhan] Modifying order orderId={Id}, price={P}, qty={Q}", orderId, newPrice, newQuantity);

            var modifyRequest = new
            {
                price = newPrice,
                quantity = newQuantity
            };

            var json = System.Text.Json.JsonSerializer.Serialize(modifyRequest);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _http.PutAsync($"v2/orders/{orderId}", content, ct);

            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(ct);
                _logger.LogError("[Dhan] Order modification failed. StatusCode={Code}. Body={Body}",
                    response.StatusCode, body);
                return false;
            }

            _logger.LogInformation("[Dhan] Order modified: {OrderId}", orderId);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Dhan] Failed to modify order orderId={Id}", orderId);
            throw new InvalidOperationException($"Failed to modify order on Dhan", ex);
        }
    }

    private static string MapOrderType(OrderType t) => t switch
    {
        OrderType.Market => "MARKET",
        OrderType.Limit => "LIMIT",
        OrderType.StopLimit => "STOP_LOSS",
        _ => "LIMIT"
    };

    private static string MapToMarketFeedKey(string exchangeSegment)
    {
        if (string.IsNullOrWhiteSpace(exchangeSegment)) return exchangeSegment ?? string.Empty;
        var seg = exchangeSegment.ToUpperInvariant();
        if (seg.Contains("_")) return seg;
        return seg switch
        {
            "NSE" => "NSE_EQ",
            "BSE" => "BSE_EQ",
            _ => seg
        };
    }

    private static bool TryMatchSecurityId(JsonElement item, int securityId)
    {
        if (item.ValueKind != JsonValueKind.Object) return false;
        if (item.TryGetProperty("securityId", out var s1))
        {
            if (s1.ValueKind == JsonValueKind.Number && s1.TryGetInt32(out var v) && v == securityId) return true;
            if (s1.ValueKind == JsonValueKind.String && int.TryParse(s1.GetString(), out var vs) && vs == securityId) return true;
        }
        if (item.TryGetProperty("security_id", out var s2))
        {
            if (s2.ValueKind == JsonValueKind.Number && s2.TryGetInt32(out var v2) && v2 == securityId) return true;
            if (s2.ValueKind == JsonValueKind.String && int.TryParse(s2.GetString(), out var vs2) && vs2 == securityId) return true;
        }
        return false;
    }

    private static bool TryFindQuoteElement(JsonDocument doc, string key, int securityId, out JsonElement element)
    {
        element = default;
        if (doc.RootElement.ValueKind == JsonValueKind.Object)
        {
            if (doc.RootElement.TryGetProperty(key, out var prop))
            {
                if (prop.ValueKind == JsonValueKind.Array)
                {
                    foreach (var it in prop.EnumerateArray())
                    {
                        if (TryMatchSecurityId(it, securityId)) { element = it; return true; }
                    }
                }
                else if (prop.ValueKind == JsonValueKind.Object)
                {
                    // Dhan may return an object keyed by security id: { "11536": { ... } }
                    var sidName = securityId.ToString();
                    if (prop.TryGetProperty(sidName, out var byId)) { element = byId; return true; }
                }
            }
            if (doc.RootElement.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object)
            {
                if (data.TryGetProperty(key, out var prop2))
                {
                    if (prop2.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var it in prop2.EnumerateArray())
                        {
                            if (TryMatchSecurityId(it, securityId)) { element = it; return true; }
                        }
                    }
                    else if (prop2.ValueKind == JsonValueKind.Object)
                    {
                        var sidName2 = securityId.ToString();
                        if (prop2.TryGetProperty(sidName2, out var byId2)) { element = byId2; return true; }
                    }
                }
            }
        }

        // Deep search fallback: traverse arrays/objects looking for an object with matching security id
        var stack = new Stack<JsonElement>();
        stack.Push(doc.RootElement);
        while (stack.Count > 0)
        {
            var cur = stack.Pop();
            if (cur.ValueKind == JsonValueKind.Array)
            {
                foreach (var a in cur.EnumerateArray()) stack.Push(a);
            }
            else if (cur.ValueKind == JsonValueKind.Object)
            {
                foreach (var p in cur.EnumerateObject())
                {
                    if (p.Value.ValueKind == JsonValueKind.Object || p.Value.ValueKind == JsonValueKind.Array)
                        stack.Push(p.Value);
                }
                if (TryMatchSecurityId(cur, securityId)) { element = cur; return true; }
            }
        }

        return false;
    }

    public class ExpRequest
    {
        //[JsonPropertyName("underlyingScrip")]
        //public int UnderlyingScrip { get; set; }


        //public string UnderlyingSeg { get; set; }
        [JsonPropertyName("underlyingScrip")]
        public int UnderlyingScrip { get; set; }

        [JsonPropertyName("underlyingSeg")]
        public string UnderlyingSeg { get; set; } = default!;
    }

    private async Task<string> GetNearestExpiryAsync(int daysOut, CancellationToken ct = default)
    {
        try
        {
            _logger.LogDebug("[Dhan] Fetching expiry dates for offset={D}", daysOut);

            // According to Dhan API, expiry dates endpoint returns available expiries

            var expRequest = new OptionChainRequest() { UnderlyingScrip = 13, UnderlyingSeg = "IDX_I" };

            //HttpContent cre = new HttpContent() { Headers = { ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json") } };
            //{
            //    new StringContent(JsonSerializer.Serialize(expRequest), Encoding.UTF8, "application/json");
            //};




            var client = new HttpClient();
            var request = new HttpRequestMessage(HttpMethod.Post, "https://api.dhan.co/v2/optionchain/expirylist");
            request.Headers.Add("Accept", "application/json");
            request.Headers.Add("access-token", _accessToken);
            request.Headers.Add("client-id", _clientId);
            var content = new StringContent("{\n  \"UnderlyingScrip\": 13,\n  \"UnderlyingSeg\": \"IDX_I\"\n}", null, "application/json");
            request.Content = content;
            var response = await client.SendAsync(request);
            response.EnsureSuccessStatusCode();
            //Console.WriteLine(await response1.Content.ReadAsStringAsync());



            //// Streamlined approach: Serialize and POST in a single line using your JSON context
            //var jsonString = JsonSerializer.Serialize(expRequest);
            //using var cre = new StringContent(jsonString, Encoding.UTF8, "application/json");
            //var response = await _http.PostAsync("v2/optionchain/expirylist", cre, ct);

            //if (!response.IsSuccessStatusCode)
            //{
            //    var body = await response.Content.ReadAsStringAsync(ct);
            //    _logger.LogError("[Dhan] Expiry dates request failed. StatusCode={Code}. Body={Body}",
            //        response.StatusCode, body);
            //    throw new InvalidOperationException($"Dhan expiry dates request failed: {response.StatusCode}");
            //}

            var expiryResponse = await response.Content.ReadFromJsonAsync(DhanJsonContext.Default.ExpiryDateResponse, ct)
                ?? throw new InvalidOperationException("Expiry dates response was null");

            if (expiryResponse.Data == null || expiryResponse.Data.Count == 0)
                throw new InvalidOperationException("No expiry dates returned from Dhan");

            // Get the expiry date at the specified offset (0 = first/nearest, 1 = second week, etc.)
            var expiryDate = daysOut < expiryResponse.Data.Count
                ? expiryResponse.Data[daysOut]
                : expiryResponse.Data[0];

            _logger.LogDebug("[Dhan] Selected expiry date: {E}", expiryDate);
            return expiryDate;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Dhan] Failed to fetch nearest expiry date for offset={D}", daysOut);
            throw new InvalidOperationException("Failed to fetch expiry dates from Dhan", ex);
        }
    }

    public void Dispose() => _http.Dispose();
}

