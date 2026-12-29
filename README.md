# FuzzyTurtle

FuzzyTurtle runs a simple strategy against a local HTTP service that models
selected Schwab API requests. The service uses synthetic data and fills orders
immediately. Its responses are assumptions for testing and have not been
verified against a live Schwab account.

## Run locally

Use the SDK selected by [global.json](global.json). From the repository root,
restore the locked dependencies and start the mock service in one terminal.

```sh
dotnet restore --locked-mode
dotnet run --project src/FuzzyTurtle --no-restore -- mock
```

In a second terminal, run one strategy decision.

```sh
dotnet run --project src/FuzzyTurtle --no-restore -- run
```

The example buys one synthetic share of F when the price is at most 10 and
the position is empty. It sells the share when the price exceeds 10. Otherwise
it holds. To exercise the sell after the buy, change the mock quote and run
the strategy again.

```powershell
Invoke-RestMethod -Method Post -Uri http://127.0.0.1:5088/simulation/quote -ContentType 'application/json' -Body '{"price":11}'
dotnet run --project src/FuzzyTurtle --no-restore -- run
```

Stop the service with Ctrl+C. Restarting it resets its in-memory state. The
client accepts only local HTTP addresses and has no live brokerage access or
credentials. The mock does not model partial fills, market hours, fees, or
brokerage authentication.

## Verify

```sh
dotnet build
dotnet format --verify-no-changes --no-restore
dotnet test --no-build
dotnet tool restore
dotnet stryker --output artifacts/stryker --skip-version-check
```
