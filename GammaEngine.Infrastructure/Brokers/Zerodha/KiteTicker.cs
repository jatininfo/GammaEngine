using System.Net.WebSockets;
using System.Reactive.Subjects;
using GammaEngine.Core.Interfaces;
using GammaEngine.Core.Models;
using Microsoft.Extensions.Logging;

namespace GammaEngine.Infrastructure.Brokers.Zerodha;

/// <summary>
/// Zerodha KiteTicker: binary WebSocket stream used as a high-precision
/// tick verifier to cross-check Dhan LTP and prevent slippage.
/// 
/// Binary packet layout (compact mode):
///   Bytes 0-3  : instrument_token (uint32 big-endian)
///   Bytes 4-7  : last_price       (uint32, divide by 100)
///   Bytes 8-11 : last_quantity    (uint32)
///   Bytes 12-15: average_price    (uint32, /100)
///   Bytes 16-19: volume           (uint32)
///   Bytes 20-23: buy_quantity     (uint32)
///   Bytes 24-27: sell_quantity    (uint32)
///   Bytes 28-31: open            (uint32, /100)
///   Bytes 32-35: high            (uint32, /100)
///   Bytes 36-39: low             (uint32, /100)
///   Bytes 40-43: close           (uint32, /100)
/// </summary>
public sealed class KiteTicker : IDataStreamer
{
    private readonly string _apiKey;
    private readonly string _accessToken;
    private readonly ILogger<KiteTicker> _logger;
    private readonly Subject<OptionStrike> _tickSubject = new();
    private ClientWebSocket? _ws;
    private CancellationTokenSource? _cts;

    // Map from Zerodha token → partial OptionStrike (populated externally)
    private readonly Dictionary<uint, string> _tokenToSymbol = new();

    public IObservable<OptionStrike> TickStream => _tickSubject;

    public KiteTicker(string apiKey, string accessToken, ILogger<KiteTicker> logger)
    {
        _apiKey      = apiKey;
        _accessToken = accessToken;
        _logger      = logger;
    }

    public async Task StartAsync(IEnumerable<string> instruments, CancellationToken ct = default)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _ws  = new ClientWebSocket();

        var uri = new Uri($"wss://ws.kite.trade?api_key={_apiKey}&access_token={_accessToken}");
        await _ws.ConnectAsync(uri, _cts.Token);
        _logger.LogInformation("[Zerodha] WebSocket connected.");

        // Subscribe to instrument tokens
        var tokens = instruments.Select(t => uint.TryParse(t, out var v) ? v : 0)
                                .Where(t => t != 0).ToArray();
        await SendSubscribeAsync(tokens, _cts.Token);

        _ = Task.Run(() => ReceiveLoopAsync(_cts.Token), _cts.Token);
    }

    private async Task SendSubscribeAsync(uint[] tokens, CancellationToken ct)
    {
        // Kite subscribe JSON message
        var msg = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
        {
            a = "subscribe",
            v = tokens
        });
        await _ws!.SendAsync(msg, WebSocketMessageType.Text, true, ct);

        // Request compact (binary) mode
        var mode = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
        {
            a = "mode",
            v = new object[] { "full", tokens }
        });
        await _ws.SendAsync(mode, WebSocketMessageType.Text, true, ct);
    }

    private async Task ReceiveLoopAsync(CancellationToken ct)
    {
        var buf = new byte[8192];
        while (!ct.IsCancellationRequested && _ws!.State == WebSocketState.Open)
        {
            try
            {
                var result = await _ws.ReceiveAsync(buf, ct);
                if (result.MessageType == WebSocketMessageType.Binary)
                    ParseBinaryPacket(buf.AsSpan(0, result.Count));
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Zerodha] ReceiveLoop error; reconnecting in 2s");
                await Task.Delay(2000, ct);
            }
        }
    }

    private void ParseBinaryPacket(ReadOnlySpan<byte> data)
    {
        // Each packet contains N instruments; first 2 bytes = number of packets
        if (data.Length < 2) return;
        int count = ReadUInt16BE(data);
        int offset = 2;

        for (int i = 0; i < count && offset + 2 <= data.Length; i++)
        {
            int packetLen = ReadUInt16BE(data.Slice(offset));
            offset += 2;
            if (offset + packetLen > data.Length) break;

            var pkt = data.Slice(offset, packetLen);
            if (pkt.Length >= 44)
            {
                uint token = ReadUInt32BE(pkt);
                decimal ltp = ReadUInt32BE(pkt.Slice(4)) / 100m;
                long volume  = ReadUInt32BE(pkt.Slice(16));

                var symbol = _tokenToSymbol.TryGetValue(token, out var s) ? s : token.ToString();

                // Emit minimal strike update; Greeks come from Dhan
                var tick = new OptionStrike
                {
                    InstrumentToken  = symbol,
                    Underlying       = "NIFTY",
                    StrikePrice      = 0m,   // filled by aggregator
                    OptionType       = "CE", // filled by aggregator
                    Expiry           = DateOnly.MinValue,
                    Ltp              = ltp,
                    Volume           = volume,
                    Timestamp        = DateTimeOffset.UtcNow
                };
                _tickSubject.OnNext(tick);
            }
            offset += packetLen;
        }
    }

    public void RegisterToken(uint token, string symbol) =>
        _tokenToSymbol[token] = symbol;

    public async Task StopAsync()
    {
        _cts?.Cancel();
        if (_ws?.State == WebSocketState.Open)
            await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "stop", default);
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        _tickSubject.OnCompleted();
        _ws?.Dispose();
        _cts?.Dispose();
    }

    private static int    ReadUInt16BE(ReadOnlySpan<byte> b) => (b[0] << 8) | b[1];
    private static uint   ReadUInt32BE(ReadOnlySpan<byte> b) =>
        ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
}
