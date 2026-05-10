# GammaEngine 2026 🚀
> **High-Frequency Nifty 50 Option Buying Engine** — Gamma-Velocity Breakout Strategy

## Quick Start

### Prerequisites
- .NET 9 SDK
- Dhan HQ account with API access
- Zerodha account (optional, for tick verification)
- QuestDB (optional, for time-series logging)

### 1. Clone & Set Environment Variables (Zero Trust)

```bash
# Required
export DHAN_ACCESS_TOKEN="your_dhan_access_token"
export DHAN_CLIENT_ID="your_dhan_client_id"

# Optional — defaults shown
export CAPITAL="500000"          # Starting capital in INR
export MAX_LOSS_PCT="0.02"       # 2% max daily loss
export QUESTDB_HOST="localhost"  # QuestDB ILP host
```

### 2. Build & Run

```bash
dotnet build GammaEngine.sln
dotnet run --project GammaEngine.App
```

### 3. Native AOT (Production — Max Speed)

```bash
dotnet publish GammaEngine.App -c Release -r linux-x64
./GammaEngine.App/bin/Release/net9.0/linux-x64/publish/GammaEngine
```

---

## Architecture

```
GammaEngine/
├── GammaEngine.Core/           # Domain Models & Interfaces
│   ├── Interfaces/             # IBroker, IStrategy, IDataStreamer
│   ├── Models/                 # OptionStrike, MarketSnapshot, TradeSignal, OrderRequest
│   └── Math/                   # BlackScholes (local Greeks), StatEngine (Welford σ)
├── GammaEngine.Infrastructure/ # Broker & persistence implementations
│   ├── Brokers/Dhan/           # DhanClient (POST /v2/optionchain) + DhanMapper
│   ├── Brokers/Zerodha/        # KiteTicker (binary WebSocket)
│   ├── Brokers/BrokerFactory   # Runtime broker resolution from env vars
│   └── Persistence/TickLogger  # QuestDB ILP + CSV fallback
├── GammaEngine.Strategies/     # Strategy brain
│   ├── GammaVelocityStrategy   # Core expert strategy (see below)
│   └── StrategyOrchestrator    # Multi-strategy aggregator + dedup
├── GammaEngine.Execution/      # Smart Order Router
│   ├── RiskManager             # Kill-switch, MTM, circuit breakers
│   └── SmartRouter             # Broker failover + Slippage Sniper
└── GammaEngine.App/            # Entry point (DI + Rx.NET reactive loop)
```

---

## The Strategy: Gamma-Velocity Breakout

Entry fires **only** when all three conditions are simultaneously true:

| Gate | Condition | Rationale |
|------|-----------|-----------|
| **Gamma Shift** | `Γ > 0.0015` | Strike is highly sensitive to price moves |
| **Volume Velocity** | Volume `> 3σ` of 20-period MA | Institutional accumulation detected |
| **OI Decay** | Opposing side OI drops `> 10%` in 5 min | Writers covering → directional commitment |

**Profitability validation** (must pass before signal is emitted):

```
(Δ · v  +  ½Γ · v²)  >  |Θ|
```
where `v` = volume z-score (velocity proxy), `Θ` = per-second time decay.

**Slippage Sniper**: Limit price = LTP + ₹0.05 (buy) or LTP − ₹0.05 (sell).

---

## Risk Controls

| Control | Setting |
|---------|---------|
| Max daily loss | 2% of capital (hard kill-switch) |
| Inactivity exit | 15-minute time-based stop |
| Circuit breaker | 3 consecutive order failures → broker failover |
| Signal cooldown | Same instrument re-entry blocked for 30 seconds |
| Min signal strength | `Moderate` (expansion/decay ratio ≥ 2×) |

---

## Adding a New Strategy

1. Create `GammaEngine.Strategies/MyStrategy.cs` implementing `IStrategy`.
2. Register in `Program.cs`: `services.AddSingleton<IStrategy, MyStrategy>();`
3. The `StrategyOrchestrator` picks it up automatically.

---

## Adding a New Broker

1. Create `GammaEngine.Infrastructure/Brokers/MyBroker/MyBrokerClient.cs` implementing `IBroker`.
2. Add a `RegisterMyBroker()` method to `BrokerFactory`.
3. Call it in `Program.cs` and add to `SmartRouter` priority list.

---

## Deployment

Deploy on a low-latency VPS in Mumbai (closest to NSE co-location):
- **DigitalOcean BLR1** or **AWS ap-south-1**
- Systemd service or Docker container
- QuestDB for tick storage, Grafana for live dashboard

```bash
# Example systemd unit
[Unit]
Description=GammaEngine Trading System

[Service]
EnvironmentFile=/etc/gammaengine/secrets.env
ExecStart=/opt/gammaengine/GammaEngine
Restart=on-failure
RestartSec=5

[Install]
WantedBy=multi-user.target
```
