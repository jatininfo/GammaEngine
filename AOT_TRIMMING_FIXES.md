# AOT/Trimming Compatibility Fixes for GammaEngine

## Overview
This document describes the comprehensive fixes applied to ensure the GammaEngine application works correctly with `PublishAot=true` and trimmed deployments.

## Problem Summary
When `PublishAot=true` is set in `GammaEngine.App.csproj`, the .NET runtime disables reflection-based JSON serialization by System.Text.Json to reduce metadata size and improve startup time. This caused `System.InvalidOperationException: Reflection-based serialization has been disabled for this application` when the code tried to serialize/deserialize POCOs without explicit metadata.

## Root Causes
1. **Reflection-based serialization in GetOptionChainAsync**: `JsonSerializer.Serialize(optionRequest, jsonOptions)` without a source-generated context
2. **Reflection-based deserialization in responses**: `ReadFromJsonAsync<JsonElement>` with no TypeInfoResolver
3. **Manual JSON building without source-gen support**: PlaceOrderAsync used string concatenation instead of typed DTOs
4. **Missing response DTOs**: No typed DTOs for API responses (PlaceOrderResponse, FundLimitResponse, PositionsResponse)

## Solutions Implemented

### 1. Created Comprehensive Source-Generated JSON Context
**File**: `GammaEngine.Infrastructure/Brokers/Dhan/DhanDtos.cs`

#### What Changed
- Added `[JsonSourceGenerationOptions]` with proper configuration:
  - `PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase` (matches Dhan API)
  - `DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull` (omit null fields)
  
- Created request DTOs:
  - `OptionChainRequest` (for POST /v2/optionchain)
  - `PlaceOrderRequest` (for POST /v2/orders)

- Created response DTOs with proper `[JsonPropertyName]` mappings:
  - `PlaceOrderResponse` (orderId, status, message)
  - `FundLimitResponse` (availabelBalance - note API typo, usedBalance, totalBalance)
  - `PositionsResponse` (data: List<Position>)
  - `Position` (unrealizedProfit, realizedProfit, qty, avgPrice)

- Added `[JsonSerializable]` attributes for all DTOs to the context

```csharp
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(OptionChainRequest))]
[JsonSerializable(typeof(PlaceOrderRequest))]
[JsonSerializable(typeof(PlaceOrderResponse))]
[JsonSerializable(typeof(FundLimitResponse))]
[JsonSerializable(typeof(PositionsResponse))]
internal partial class DhanJsonContext : JsonSerializerContext { }
```

### 2. Updated DhanClient.GetOptionChainAsync
**File**: `GammaEngine.Infrastructure/Brokers/Dhan/DhanClient.cs`

#### Before
```csharp
var jsonOptions = new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
};
var json = JsonSerializer.Serialize(optionRequest, jsonOptions); // REFLECTION-BASED ?
```

#### After
```csharp
// Use source-generated serializer context to support AOT/trim builds
var json = JsonSerializer.Serialize(optionRequest, DhanJsonContext.Default.OptionChainRequest);
```

**Why**: Uses pre-generated TypeInfo at compile time instead of runtime reflection.

### 3. Updated DhanClient.PlaceOrderAsync
**File**: `GammaEngine.Infrastructure/Brokers/Dhan/DhanClient.cs`

#### Before
```csharp
// Manual JSON string building (brittle, hard to maintain)
var orderJson = 
    "{" +
    "\"dhanClientId\":\"" + JsonEscape(_clientId) + "\"," +
    // ... concatenation ...
    "}";

var result = await response.Content.ReadFromJsonAsync<JsonElement>(ct); // REFLECTION-BASED ?
var orderId = result.GetProperty("orderId").GetString()!;
```

#### After
```csharp
// Use typed request DTO with source-gen serialization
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

// Use typed response DTO with source-gen deserialization
var orderResponse = await response.Content.ReadFromJsonAsync(
    DhanJsonContext.Default.PlaceOrderResponse, ct)
    ?? throw new InvalidOperationException("Order response was null");

return orderResponse.OrderId;
```

**Benefits**:
- Type-safe request/response handling
- No string concatenation (better maintenance)
- Compile-time metadata generation
- AOT-compatible

### 4. Updated DhanClient.GetAvailableMarginAsync
**File**: `GammaEngine.Infrastructure/Brokers/Dhan/DhanClient.cs`

#### Before
```csharp
var doc = await response.Content.ReadFromJsonAsync<JsonElement>(ct); // REFLECTION-BASED ?
return doc.GetProperty("availabelBalance").GetDecimal();
```

#### After
```csharp
var fundResponse = await response.Content.ReadFromJsonAsync(
    DhanJsonContext.Default.FundLimitResponse, ct)
    ?? throw new InvalidOperationException("Fund limit response was null");
return fundResponse.AvailableBalance;
```

### 5. Updated DhanClient.GetDayMtmAsync
**File**: `GammaEngine.Infrastructure/Brokers/Dhan/DhanClient.cs`

#### Before
```csharp
var doc = await response.Content.ReadFromJsonAsync<JsonElement>(ct); // REFLECTION-BASED ?
decimal mtm = 0;
if (doc.TryGetProperty("data", out var data))
    foreach (var pos in data.EnumerateArray())
        mtm += pos.GetProperty("unrealizedProfit").GetDecimal();
```

#### After
```csharp
var positionsResponse = await response.Content.ReadFromJsonAsync(
    DhanJsonContext.Default.PositionsResponse, ct)
    ?? throw new InvalidOperationException("Positions response was null");

decimal mtm = 0;
if (positionsResponse.Data != null)
    foreach (var pos in positionsResponse.Data)
        mtm += pos.UnrealizedProfit;
```

### 6. Updated DhanJsonContext.cs
**File**: `GammaEngine.Infrastructure/Brokers/Dhan/DhanJsonContext.cs`

Converted from a standalone source-gen definition to a proper partial class that works with the source-gen context defined in `DhanDtos.cs`.

## API Compliance Notes

### Dhan API Endpoints Used
1. **POST /v2/optionchain** 
   - Request: OptionChainRequest (underlyingScrip, underlyingSeg, expiryDate)
   - Response: Parsed with JsonDocument (dynamic structure with callOptions/putOptions)

2. **POST /v2/orders** 
   - Request: PlaceOrderRequest (all order details)
   - Response: PlaceOrderResponse (orderId, status, message)

3. **GET /v2/fundlimit** 
   - Response: FundLimitResponse (availabelBalance - note Dhan API typo)

4. **GET /v2/positions** 
   - Response: PositionsResponse (data: array of Position)

### Property Name Mapping
All DTOs use `[JsonPropertyName]` attributes to map C# camelCase properties to Dhan's camelCase JSON properties. The `JsonSourceGenerationOptions` ensures automatic camelCase conversion via `JsonKnownNamingPolicy.CamelCase`.

## Testing & Validation

### Build Verification
```bash
dotnet build  # ? Successful
```

### AOT Publishing (Recommended)
```bash
dotnet publish -c Release -p:PublishAot=true
```

The application should now publish without reflection-based JSON serialization errors.

## Best Practices Going Forward

1. **Always use source-gen for new JSON serialization**:
   ```csharp
   // ? Good
   var json = JsonSerializer.Serialize(obj, MyContext.Default.MyType);
   var result = await response.Content.ReadFromJsonAsync(MyContext.Default.MyType, ct);
   
   // ? Avoid
   var json = JsonSerializer.Serialize(obj);
   var result = await response.Content.ReadFromJsonAsync<MyType>(ct);
   ```

2. **Create typed DTOs for all API requests/responses** instead of JsonElement

3. **Use `[JsonPropertyName]` attributes** for field name mapping

4. **Document API contracts** in DTOs with XML comments

5. **Test both trimmed and non-trimmed builds** during development

## Files Modified

| File | Changes |
|------|---------|
| `DhanDtos.cs` | Added source-gen context, response DTOs, JsonPropertyName mappings |
| `DhanClient.cs` | Replaced reflection-based serialization with source-gen serialization in 4 methods |
| `DhanJsonContext.cs` | Simplified to partial class declaration |

## Performance Impact

? **Positive**:
- Smaller trimmed binary (unused metadata removed)
- Faster JSON serialization (AOT compilation, no reflection)
- Reduced memory footprint at runtime

## Backwards Compatibility

? **Maintained**:
- Public API unchanged
- Method signatures identical
- Response handling identical
- Error handling preserved

## References
- [Dhan API Documentation](https://api.dhan.co/v2/)
- [System.Text.Json Source Generation](https://docs.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/source-generation)
- [.NET AOT Deployment](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/)
- [Trimming .NET Applications](https://learn.microsoft.com/en-us/dotnet/core/deploying/trimming/trim-self-contained)
