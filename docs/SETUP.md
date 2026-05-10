# GammaEngine — Setup & Quick Start

This guide explains how to set up the repository in a fresh environment and how to run the application for local development.

## Prerequisites

- .NET 9 SDK installed (verify with `dotnet --version`).
- Git.
- API keys for brokers you plan to use (see BrokerFactory for required env vars).

## Clone

```bash
git clone <repo-url>
cd GammaEngine
```

## Restore, Build, Run

```bash
dotnet restore
dotnet build
dotnet run --project GammaEngine.App
```

Run a specific project (example: app):

```bash
dotnet run --project GammaEngine.App --configuration Debug
```

## Environment variables

BrokerFactory reads secrets from environment variables. Required variables (example):

- `DHAN_ACCESS_TOKEN`
- `DHAN_CLIENT_ID`

Set them for the session:

PowerShell (session only):
```powershell
$env:DHAN_ACCESS_TOKEN = "eyJ0eXAiOiJKV1QiLCJhbGciOiJIUzUxMiJ9.eyJpc3MiOiJkaGFuIiwicGFydG5lcklkIjoiIiwiZXhwIjoxNzc3ODA1Mjg5LCJpYXQiOjE3Nzc3MTg4ODksInRva2VuQ29uc3VtZXJUeXBlIjoiU0VMRiIsIndlYmhvb2tVcmwiOiIiLCJkaGFuQ2xpZW50SWQiOiIxMTAzNzg4NzgwIn0.J_IRkAszKXBe-X9flZzvUYHtuF1cGqXNHz0LbndC2qzITdkfKzsOw944ZFgaeOn0QaFdmmU0ZseZ7gfSr0y14g"
$env:DHAN_CLIENT_ID = "1103788780"
```

Bash/macOS/Linux:
```bash
export DHAN_ACCESS_TOKEN="<token>"
export DHAN_CLIENT_ID="<client-id>"
```

Persisted on Windows (cmd):
```cmd
setx DHAN_ACCESS_TOKEN "<token>"
setx DHAN_CLIENT_ID "<client-id>"
```

Alternative (local dev): use .NET user-secrets in the `GammaEngine.App` project:
```bash
dotnet user-secrets init --project GammaEngine.App
dotnet user-secrets set "DHAN_ACCESS_TOKEN" "<token>" --project GammaEngine.App
```

## Configuration & extension points

- Register brokers in the app bootstrap (see `GammaEngine.Infrastructure.Brokers.BrokerFactory`):
```csharp
var factory = new BrokerFactory(loggerFactory)
    .RegisterDhan()
    .RegisterZerodha();

var dhan = factory.Get("Dhan");
```

- To add a new broker implement `GammaEngine.Core.Interfaces.IBroker` and register it with `BrokerFactory`.

## Troubleshooting

- "Environment variable 'X' is not set": set the required env var or user-secret; `BrokerFactory` throws this intentionally.
- Missing metadata / CS0006: build the solution from the repository root so project references are built: `dotnet build`.
- If you encounter `CS0234` referencing `Math.Abs`, ensure `MarketSnapshot.cs` uses `System.Math.Abs(...)` or includes `using System;`.

## Notes

- `BrokerFactory.RegisterZerodha()` currently configures Zerodha as a data streamer only — see comments in code for details.
- Keep API keys out of source control and use environment variables, secret stores, or CI secret mechanisms.

If you need additional setup instructions (CI, Docker, or Azure deployment), provide details about your target environment.