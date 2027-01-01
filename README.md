# FuzzyTurtle

FuzzyTurtle replays strategies offline. A separate C# importer can retrieve
historical SPY bars from a local IBKR paper Gateway. The separate
[paper runner](docs/paper.md) observes by default and can submit and
cancel one-share SPY paper orders with explicit opt-in.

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

The [IBKR importer](src/FuzzyTurtle.History) requests regular-session SPY
trades in five-minute bars. Supply two UTC dates in `yyyy-MM-dd` format.
The range starts at midnight on the first date and excludes the second
date. Omit both dates for the five days ending 20 minutes ago. Every
range must end at least 20 minutes ago to avoid the subscription window described in
[IBKR error 2188](https://www.interactivebrokers.com/docs/tws-api/doc/error/codes).
Availability depends on your data permissions.

After the locked restore above, run `dotnet build -c Release --no-restore`
from the repository root. The solution builds the [IBKR client from source](docs/ibkr.md).
The importer and paper runner need Gateway. Offline replay runs without it.

Before running, verify that IB Gateway is in paper mode with read-only
API access restricted to localhost on port 4002. Use shares for historical
volume. The tool uses client ID 37 and checks that all account identifiers
start with DU after connecting. It cannot verify the read-only setting.

Run from the repository root in PowerShell 7 on Windows. The CSV stays
in your local application data directory.

```powershell
$data = New-Item -ItemType Directory -Force -Path "$env:LOCALAPPDATA\FuzzyTurtle"
$csv = Join-Path $data "spy-$([DateTime]::UtcNow.Ticks).csv"
dotnet run --project src/FuzzyTurtle.History -c Release --no-build -- 2026-06-01 2026-06-15 > $csv
if ($LASTEXITCODE -eq 0) {
  Get-Content $csv | dotnet run --project src/FuzzyTurtle --no-restore -- --replay-spy
}
```

The importer checks completed bars against the regular sessions IBKR
returns. It writes CSV to standard output and coverage details to standard
error. A session absent from the schedule and the bars can go undetected.

- Exit code 0 means the bars match the supplied schedule.
- Exit code 2 means bars are missing or unexpected. Inspect the reported
  UTC timestamps before replay. The CSV retains unexpected bars and leaves
  gaps unfilled. The example skips replay in this case.
- Exit code 1 means the import failed. Conflicting bars, invalid rows and
  ranges with no completed bars produce no CSV rows.

### Extend a local SPY file

Use the same start date and advance the exclusive UTC end date. Pass the
path directly to the importer. Redirecting output to the file would
truncate it before the importer reads it.

```powershell
$csv = Join-Path $data "spy.csv"
dotnet run --project src/FuzzyTurtle.History -c Release --no-build -- --update $csv 2026-06-01 2026-06-15
dotnet run --project src/FuzzyTurtle.History -c Release --no-build -- --update $csv 2026-06-01 2026-06-22
```

The first run creates the file if needed. All saved bars must fall inside
the requested range. Downloads resume at midnight UTC on the last saved
bar's date. The importer checks prices and volume for every saved bar on
that date. It leaves earlier gaps and corrections alone.

Coverage warnings (exit 2) and failures (exit 1) leave the file unchanged.
On success, the importer writes a replacement beside the original and
renames it into place only if there are new rows. Run one update at a time
per file. Diagnostics go to standard error.

Keep downloads private and follow the data provider's terms for storage and reuse.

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
Get-Content spy.csv | dotnet run --project src/FuzzyTurtle --no-restore -- --replay-spy 2026-06-08
```

Select sessions before replay. The app reads the file into memory. Supply
a UTC date (`yyyy-MM-dd`) to start replay at the first bar that starts on
or after that date. Replay fails if no such bar exists. All earlier closes
warm up the 9- and 21-period EMAs. Without a date, the first half of the
rows (rounded down) serve as warm-up.

Use `--compare-spy` in place of `--replay-spy` with the same optional UTC
date to compare 5/13, 9/21 and 12/26 in that order. Each pair warms up on
the same earlier rows and starts the held-out interval with no shares,
pending orders or accumulated gains or losses. If history is short, each
EMA continues to initialize during replay. The command prints a separate
trace and summary for each pair without ranking them.

Replay starts flat. When the fast EMA crosses above
the slow EMA, the strategy proposes buying 10 shares if flat. A downward
crossing while long proposes selling all 10. Equality preserves the last
strict relationship.

The simulation fills each market order at the next supplied bar's open
with one cent per share of adverse slippage, bounded by that bar's range.
The fill timestamp identifies the bar. Gaps advance neither average until
another row arrives. Orders can carry across sessions. The final report
marks open shares at the last close and leaves unfilled orders pending.

Equity starts at zero and tracks cumulative net P&L in dollars. At each
replay close, the simulator adds the closing value of open shares to cash
after fills and fees. Pending orders have no effect. Drawdown measures how
far equity has fallen from its highest value so far, including the starting
zero. The summary gives the largest such decline and the peak from which
it began. Ties use the first decline. Intrabar swings are excluded.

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
