# FuzzyTurtle

FuzzyTurtle replays strategies offline. A separate C# importer can retrieve
historical SPY bars from a local IBKR paper Gateway.

## Run locally

Use a stable .NET SDK compatible with [global.json](global.json). From the
repository root, run

```sh
dotnet restore --locked-mode
dotnet run --project src/FuzzyTurtle --no-restore
```

With no arguments or `--dry-run`, the app reports dry-run mode and exits.
Unsupported arguments, including `--live`, return exit code 2.

## Import SPY history from a paper Gateway

The [IBKR importer](src/FuzzyTurtle.History) requests five days of
regular-session SPY trades in five-minute bars. It ends the request 20
minutes in the past to avoid the subscription window described in
[IBKR error 2188](https://www.interactivebrokers.com/docs/tws-api/doc/error/codes).
Availability depends on your data permissions.

After the locked restore above, run `dotnet build -c Release --no-restore`
from the repository root. The solution builds the [IBKR client from source](docs/ibkr.md).
Only the import command needs a running Gateway.

Before running, verify that IB Gateway is in paper mode with read-only
API access restricted to localhost on port 4002. Use shares for historical
volume. The tool uses client ID 37 and checks that all account identifiers
start with DU after connecting. It cannot verify the read-only setting.

Run from the repository root in PowerShell 7 on Windows. The CSV stays
in your local application data directory.

```powershell
$data = New-Item -ItemType Directory -Force -Path "$env:LOCALAPPDATA\FuzzyTurtle"
$csv = Join-Path $data "spy-$([DateTime]::UtcNow.Ticks).csv"
dotnet run --project src/FuzzyTurtle.History -c Release --no-build > $csv
if ($LASTEXITCODE -eq 0) {
  Get-Content $csv | dotnet run --project src/FuzzyTurtle --no-restore -- --replay-spy
}
```

The importer writes completed bars only after the request finishes.
Check session coverage before replay. Missing intervals stay absent,
so the next supplied bar can follow a gap. Keep downloads private and
follow the data provider's terms for storage and reuse.

## Replay SPY offline

Supply a headerless CSV of completed five-minute SPY bars in chronological
order. Each row contains the UTC start time, open, high, low, close and
whole-share volume. All six fields are required. This synthetic row shows
the format.

```text
2026-06-01 13:30:00,100.00,101.25,99.75,100.50,15240
```

In PowerShell, run

```powershell
Get-Content spy.csv | dotnet run --project src/FuzzyTurtle --no-restore -- --replay-spy
```

Select sessions before replay. The app reads the file into memory and
uses the first half of the rows (rounded down) to warm up 9- and 21-period
EMAs of closing prices. Replay starts flat. When the fast EMA crosses above
the slow EMA, the strategy proposes buying 10 shares if flat. A downward
crossing while long proposes selling all 10. Equality preserves the last
strict relationship.

The simulation fills each market order at the next supplied bar's open
with one cent per share of adverse slippage, bounded by that bar's range.
The fill timestamp identifies the bar. Gaps advance neither average until
another row arrives. Orders can carry across sessions. The final report
marks open shares at the last close and leaves unfilled orders pending.

The simulation assumes zero commission. For each ten-share sale it adds
[$20.60 per million dollars of proceeds](https://www.sec.gov/rules-regulations/fee-rate-advisories/2026-2)
and [$0.000195 per share](https://www.finra.org/sites/default/files/2024-11/sr-finra-2024-019.pdf#page=196),
then rounds the sum up to cents. These fixed 2026 assumptions apply to every
input date. Actual [Schwab industry fees](https://www.schwab.com/legal/schwab-pricing-guide-for-individual-investors)
can differ. The simulation omits dividends, financing, liquidity constraints
and partial fills.

## Design notes

- [Design principles](docs/principles.md) explain how to weigh trade-offs.
- [Shared vocabulary](docs/glossary.md) defines the terms used in the design.
- [Use cases](docs/use-cases.md) describe outcomes to consider when testing a change.

These notes guide design discussions. They do not describe available features
or commit the project to building them.

## Development

The [CI workflow](.github/workflows/ci.yml) builds the full solution in
Release mode, verifies formatting, runs xUnit tests and checks C# with
CodeQL. Run Stryker from each test project directory as shown in CI.
The [Stryker configuration](stryker-config.json) requires a 100% mutation
score for each target. See [IBKR build checks](docs/ibkr.md#build-checks)
for coverage.

Restore dependencies in locked mode with `dotnet restore --locked-mode`.
When intentionally updating versions in [Directory.Packages.props](Directory.Packages.props),
run `dotnet restore --force-evaluate -p:RestoreLockedMode=false` and review
the resulting `packages.lock.json` changes before committing them.

## Licensing

Original FuzzyTurtle code is [MIT licensed](LICENSE) unless otherwise
indicated. The IBKR SDK is GPL-3.0-or-later. See [third-party
notices](THIRD-PARTY-NOTICES.md) for the combined works' terms.
