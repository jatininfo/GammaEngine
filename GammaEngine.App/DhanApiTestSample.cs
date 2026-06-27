using System;
using System.Threading.Tasks;
using GammaEngine.Infrastructure.Brokers.Dhan;
using Microsoft.Extensions.Logging;

namespace GammaEngine.App;

/// <summary>
/// Basic sample to verify all Dhan APIs are working correctly.
/// Replace the token and clientId with real credentials to test.
/// </summary>
public static class DhanApiTestSample
{
    public static async Task TestAllApisAsync()
    {
        // IMPORTANT: Replace with your real token and clientId
        var token = "eyJ0eXAiOiJKV1QiLCJhbGciOiJIUzUxMiJ9.eyJpc3MiOiJkaGFuIiwicGFydG5lcklkIjoiIiwiZXhwIjoxNzgyMDI2NzkyLCJpYXQiOjE3ODE5NDAzOTIsInRva2VuQ29uc3VtZXJUeXBlIjoiU0VMRiIsIndlYmhvb2tVcmwiOiIiLCJkaGFuQ2xpZW50SWQiOiIxMTAzNzg4NzgwIn0.Ik0MmyQoaTQYtsm9THZ2-PihttsyjG8OrIWlIeLTcEMqF4zYJsMAqeNAg-6YkmfrdlYHYfOGez1IQrgOl4W8_A";
        var clientId = "1103788780";

        using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole().SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Debug));
        var logger = loggerFactory.CreateLogger<DhanClient>();

        using var client = new DhanClient(token, clientId, logger);

        try
        {
            Console.WriteLine("=== Dhan API Test Sample ===\n");

            // Test 1: Connect
            Console.WriteLine("1. Testing ConnectAsync...");
            await client.ConnectAsync();
            Console.WriteLine($"   ? Connected: {client.IsConnected}\n");

            // Test 2: Get Expiry Dates
            Console.WriteLine("2. Testing GetNearestExpiryAsync (via GetOptionChainAsync)...");
            try
            {
                var snapshot = await client.GetOptionChainAsync("NIFTY", expiryDaysOut: 0);
                Console.WriteLine($"   ? Fetched {snapshot.Strikes.Count} strikes");
                Console.WriteLine($"   - Underlying: {snapshot.Underlying}");
                Console.WriteLine($"   - Underlying LTP: {snapshot.UnderlyingLtp}");
                Console.WriteLine($"   - Calls: {snapshot.Calls.Count()}, Puts: {snapshot.Puts.Count()}\n");

                // Assuming snapshot.Strikes is a collection of objects, where each object has a Volume property
                // and you want to find the top 5 with the highest volume.

                // Sort the strikes by Volume in descending order
                var top5ByVolume = snapshot.Strikes
                    .OrderByDescending(strike => strike.Volume) // Replace 'Volume' with the actual property name if it's different
                    .Take(8)
                    .GroupBy(i=>i.OptionType)
                    .ToList();

                Console.WriteLine("Top 5 options by Volume:");
                foreach (var strikes in top5ByVolume)
                {
                    foreach (var strike in strikes)
                    {
                        // Adjust these Console.WriteLine statements based on the properties available on your strike objects
                        Console.WriteLine($" - {strikes.Key} : Strike Price: {Convert.ToInt16(strike.StrikePrice)}, Volume: {strike.Volume}");
                    }
                    Console.WriteLine("_______________________________________________");
                }
                Console.WriteLine();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"   ? Error: {ex.Message}\n");
            }

            // Test 3: Get Available Margin
            Console.WriteLine("3. Testing GetAvailableMarginAsync...");
            try
            {
                var margin = await client.GetAvailableMarginAsync();
                Console.WriteLine($"   ? Available Margin: ?{margin}\n");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"   ? Error: {ex.Message}\n");
            }

            // Test 4: Get Day MTM
            Console.WriteLine("4. Testing GetDayMtmAsync...");
            try
            {
                var mtm = await client.GetDayMtmAsync();
                Console.WriteLine($"   ? Day MTM: ?{mtm}\n");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"   ? Error: {ex.Message}\n");
            }

            // Test 5: Get Order Book
            Console.WriteLine("5. Testing GetOrderBookAsync...");
            try
            {
                var orderBook = await client.GetOrderBookAsync();
                Console.WriteLine($"   ? Fetched {orderBook.Count} orders");
                if (orderBook.Count > 0)
                {
                    var first = orderBook[0];
                    Console.WriteLine($"   - First Order ID: {first.OrderId}");
                    Console.WriteLine($"   - Status: {first.OrderStatus}");
                    Console.WriteLine($"   - Filled: {first.FilledQuantity}/{first.Quantity}\n");
                }
                else
                {
                    Console.WriteLine("   (No orders in book)\n");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"   ? Error: {ex.Message}\n");
            }

            // Test 6: Get Quote
            Console.WriteLine("6. Testing GetQuoteAsync...");
            try
            {
                // Try to resolve a valid security id for NIFTY via instruments lookup; fallback to hardcoded id
                int? niftyId = await client.FindSecurityIdBySymbolAsync("NIFTY", "INDEX");
                // Use a known sample security id from Dhan docs as fallback (NSE_EQ sample)
                var useId = niftyId ?? 11536; // fallback to example id from docs
                var useSegment = niftyId != null ? "INDEX" : "NSE_EQ";
                var quote = await client.GetQuoteAsync(useId, useSegment);
                Console.WriteLine($"   ? Quote retrieved");
                Console.WriteLine($"   - Last Price: ?{quote.LastPrice}");
                if (quote.Ohlc != null)
                {
                    Console.WriteLine($"   - High: ?{quote.Ohlc.High}, Low: ?{quote.Ohlc.Low}");
                }
                else
                {
                    Console.WriteLine($"   - High: ?{quote.HighPrice}, Low: ?{quote.LowPrice}");
                }
                Console.WriteLine($"   - Bid: ?{quote.Bid}, Ask: ?{quote.Ask}\n");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"   ? Error: {ex.Message}\n");
            }

            // Test 7: Disconnect
            // Additional tests: instruments search, historical OHLC, fund limit
            Console.WriteLine("\n=== Additional tests: Instruments, Historical, Funds ===");
            try
            {
                Console.WriteLine("A. Instruments search for 'RELIANCE' (NSE)");
                var inst = await client.SearchInstrumentsAsync("RELIANCE", "NSE_EQ");
                Console.WriteLine($"   ? Found: {inst.Count} instruments (showing up to 3)");
                foreach (var i in inst.Take(3)) Console.WriteLine($"   - {i.TradingSymbol} -> {i.SecurityId}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"   ? Error: {ex.Message}");
            }

            try
            {
                Console.WriteLine("B. Historical OHLC for sample security 11536 (last 5 days)");
                var hist = await client.GetHistoricalOhlcAsync(11536, DateTime.UtcNow.AddDays(-5), DateTime.UtcNow);
                Console.WriteLine($"   ? Points: {hist.Count}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"   ? Error: {ex.Message}");
            }

            try
            {
                Console.WriteLine("C. Fund limit / available margin");
                var funds = await client.GetFundLimitAsync();
                Console.WriteLine($"   ? Available balance: {funds?.AvailableBalance}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"   ? Error: {ex.Message}");
            }
            Console.WriteLine("7. Testing DisconnectAsync...");
            await client.DisconnectAsync();
            Console.WriteLine($"   ? Disconnected: {!client.IsConnected}\n");

            Console.WriteLine("=== Test Complete ===");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Fatal error: {ex}");
        }
    }

    /// <summary>
    /// Sample: Place a limit order for testing
    /// Note: This will place a real order, so use with caution!
    /// </summary>
    public static async Task TestPlaceOrderAsync()
    {
        var token = "YOUR_TOKEN_HERE";
        var clientId = "YOUR_CLIENT_ID_HERE";

        using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
        var logger = loggerFactory.CreateLogger<DhanClient>();

        using var client = new DhanClient(token, clientId, logger);

        try
        {
            await client.ConnectAsync();

            // Example: Place a limit order
            var order = new GammaEngine.Core.Models.OrderRequest
            {
                InstrumentToken = "12345", // Security ID of the instrument
                Side = GammaEngine.Core.Models.OrderSide.Buy,
                Quantity = 1,
                OrderType = GammaEngine.Core.Models.OrderType.Limit,
                LimitPrice = 5000m,
                Product = GammaEngine.Core.Models.ProductType.MIS
            };

            var orderId = await client.PlaceOrderAsync(order);
            Console.WriteLine($"Order placed successfully. Order ID: {orderId}");

            // Get order details
            var orderDetails = await client.GetOrderDetailsAsync(orderId);
            Console.WriteLine($"Order Status: {orderDetails.OrderStatus}");

            // Modify the order (change price)
            var modified = await client.ModifyOrderAsync(orderId, 5100m, 1);
            Console.WriteLine($"Order modified: {modified}");

            // Cancel the order
            var cancelled = await client.CancelOrderAsync(orderId);
            Console.WriteLine($"Order cancelled: {cancelled}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error: {ex.Message}");
        }
    }
}
