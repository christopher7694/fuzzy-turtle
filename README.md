# FuzzyTurtle

FuzzyTurtle is a C# console application for offline strategy replay.
It makes no broker connection.

## Run locally

Use a stable .NET SDK compatible with [global.json](global.json). From the
repository root, run

```sh
dotnet restore --locked-mode
dotnet run --project src/FuzzyTurtle --no-restore
```

With no arguments or `--dry-run`, the app reports dry-run mode and exits.
Unsupported arguments, including `--live`, return exit code 2.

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

The [CI workflow](.github/workflows/ci.yml) builds in Release mode, verifies
formatting, runs xUnit tests and checks C# with CodeQL. The
[Stryker configuration](stryker-config.json) requires a 100% mutation score.

Restore dependencies in locked mode with `dotnet restore --locked-mode`.
When intentionally updating versions in [Directory.Packages.props](Directory.Packages.props),
run `dotnet restore --force-evaluate -p:RestoreLockedMode=false` and review
the resulting `packages.lock.json` changes before committing them.
