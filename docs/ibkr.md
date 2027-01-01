# Interactive Brokers client

Run `dotnet restore --locked-mode` and `dotnet build -c Release --no-restore`
at the repository root. The [solution](../FuzzyTurtle.slnx) compiles the
official TWS API 10.54.01 C# source, including generated Protobuf classes.
No SDK download, installer, code generator or Gateway is needed to build.
See [importing SPY history](../README.md#import-spy-history-from-a-paper-gateway)
for the local paper connection.

## Paper connection

The [client library](../src/FuzzyTurtle.InteractiveBrokers) connects only
to 127.0.0.1 on port 4002. Confirm paper mode and read-only API access in
Gateway before connecting. Use a positive client ID unique to the session.

```csharp
await using var client = await IbkrClient.ConnectAsync(
    38, TimeSpan.FromSeconds(15), cancellationToken);
```

The timeout and cancellation token apply to connection setup, including
the handshake. The client waits for the next valid ID and a nonempty
account list with only DU prefixes. These checks cannot verify Gateway's
read-only setting. Await `client.Disconnected` to observe session termination,
including disposal. The client never reconnects automatically.

## Resolve a stock or ETF

Use a connected client to look up the symbol, currency and primary listing
exchange. The client requests a SMART-routed stock contract. For example,
to resolve SPY on the same connection, run

```csharp
var spy = await client.ResolveContractAsync(
    new Stock("SPY", "USD", "ARCA"),
    TimeSpan.FromSeconds(15),
    cancellationToken);
```

The client waits for the end of the response. It returns an immutable
`IbkrContract` with the contract ID, symbol, currency, exchange, primary
exchange, security type and trading class. An empty or ambiguous result
raises `InvalidOperationException`. A missing or nonpositive contract ID
raises `InvalidDataException`. A request error from the Gateway raises
`IbkrRequestException` with the request ID and numeric error code.

Overlapping lookups have independent IDs. A timeout or cancellation stops
the local wait. The client also sends a cancellation to Gateways that
support it (protocol 215 or later). Late messages for retired IDs are
ignored. A disconnect fails pending lookups and the caller must open a
new connection. The client does not retry requests.

## Request historical bars

Use the resolved contract to request five-minute trades during regular
trading hours. The client converts the end time to UTC at second precision.
The duration is a positive number of days.

```csharp
var bars = await client.GetHistoricalBarsAsync(
    spy, DateTimeOffset.UtcNow, 5, TimeSpan.FromSeconds(45), cancellationToken);
```

Each request returns a read-only list in Gateway order after the end
marker. An empty response returns an empty list. The client neither fills
gaps nor drops a potentially incomplete last bar. Each `HistoricalBar`
contains a UTC start time, open, high, low, close, volume, weighted average
price and trade count. The SDK reports omitted stock prices as zero, so
the client treats zero prices as unknown. Missing measurements are null.

History and contract lookups share a request ID sequence. A timeout or
cancellation sends a history cancellation and retires that ID. Gateway
request errors raise `IbkrRequestException` without returning partial data.
The client makes one request per call, with no retries or streaming updates.

The [history command](../src/FuzzyTurtle.History) uses this client to
resolve SPY. By default it downloads five days of trades ending 20 minutes
in the past. Explicit UTC dates also support
[incremental updates](../README.md#extend-a-local-spy-file).
It validates the entire response before writing completed bars to CSV.
Missing prices or volume fail the import. The library exposes no order
operations.

## Retrieve a range of historical bars

Use `GetHistoricalRangeAsync` for five-minute regular-session trades over
an explicit interval. For example, request the last 14 days up to a
delayed cutoff.

```csharp
var end = DateTimeOffset.UtcNow.AddMinutes(-20);
var range = await client.GetHistoricalRangeAsync(
    spy, end.AddDays(-14), end, TimeSpan.FromSeconds(45),
    cancellationToken: cancellationToken);
```

The range includes bars that start at or after the requested start and
finish at or before the end. The client sorts by start time, collapses
identical observations and raises `InvalidDataException` if two bars at
the same time disagree. Gaps stay absent. A successful result does not
guarantee full session coverage.

Each call requests five days at a time, advancing up to four days per
page even when the response is empty. It waits one second between pages.
This pacing applies only within one range call. The timeout applies to
each request. Cancellation interrupts a pending request or the wait
between pages. Errors stop retrieval without returning partial results.

Pass an optional `IProgress<DateTimeOffset>` as `progress` to receive each
merged page's UTC end time. The client holds the range in memory.

## Request historical trading schedules

Use the same resolved contract, end time and duration as a bar request to
ask for regular trading sessions. For example, run

```csharp
var schedule = await client.GetHistoricalScheduleAsync(
    spy, DateTimeOffset.UtcNow.AddMinutes(-20), 5, TimeSpan.FromSeconds(45), cancellationToken);
```

`HistoricalSchedule` preserves the Gateway's reported range, time zone ID
and ordered list of sessions. Each `TradingSession` carries the trading
date assigned by IBKR, which can differ from the calendar date on which
the session starts. The start and end use `DateTimeOffset`, so callers
can compare them directly with UTC bar timestamps.

The client uses the host's `TimeZoneInfo` database. It resolves `US/Eastern`
through `America/New_York` and retains the original ID in the result.
An unknown zone, an ambiguous or nonexistent local time, or a session
whose end is at or before its start fails the request. The client leaves
empty schedules empty. A schedule alone cannot establish trading activity
or explain a missing bar.

Schedules share request IDs, timeout handling and cancellation with
historical bars. The schedule response completes the request in one
callback.

## Check historical coverage

Compare a range with regular sessions for the same contract. Supply a
schedule that covers the entire interval. For example, reuse the same
end time for both requests.

```csharp
var end = DateTimeOffset.UtcNow.AddMinutes(-20);
var start = end.AddDays(-14);
var timeout = TimeSpan.FromSeconds(45);
var schedule = await client.GetHistoricalScheduleAsync(spy, end, 14, timeout, cancellationToken);
var bars = await client.GetHistoricalRangeAsync(spy, start, end, timeout,
    cancellationToken: cancellationToken);
var coverage = HistoricalCoverage.Analyze(schedule, bars, start, end);
```

`Analyze` works offline. It counts distinct five-minute intervals anchored
at each session open that fit entirely inside both the session and the
requested range. It compares all supplied bars with those intervals.

- `Missing` lists expected starts with no observation.
- `Unexpected` lists starts outside the expected set, including off-grid
  times and bars outside the requested range.
- `Conflicting` lists starts where observations differ. Identical copies
  count once.
- `IncompleteSessions` lists sessions with at least one missing or
  conflicting expected start in the requested range.

The timestamp lists are sorted in UTC. A bar with a missing field still
counts as present. A missing bar tells us nothing about trading activity.
The report cannot detect sessions omitted from the supplied schedule.
An empty schedule yields zero expected bars.

## Build checks

The [build project](../external/InteractiveBrokers/CSharpAPI.csproj) uses
the repository's .NET 11 target and locked Google.Protobuf 3.36.2 package.
The original multi-target project in `client/` is kept for reference.
Build and CodeQL compile the same solution. The upstream project treats
warnings as errors and has its own build and editor settings. Formatting
excludes the original client files so updates can be compared byte for byte.
Offline tests exercise CSV conversion and use a simulated Gateway on an
ephemeral loopback port. Stryker targets the replay application and client
library separately. CI never connects to a broker.

## Source provenance

The [manifest](../external/InteractiveBrokers/upstream.json) records the
SDK version and SHA-256 hashes of the Windows installer and upstream files.
Run `./eng/Test-IbkrSource.ps1` in PowerShell 7 to repeat CI's offline
check. It covers the client, schemas, version and license files. Our build
project, settings and lockfile stay outside that inventory.

On Windows, add `-Installer <path>` to verify the installer's hash and
Interactive Brokers Group, Inc. signature. CI has no installer. A matching
manifest alone cannot prove that a new export came from a signed installer.

[IBKR announced GPL licensing from 10.49](https://www.interactivebrokers.com/docs/tws-api/changelog/2026/8/3).
See [third-party notices](../THIRD-PARTY-NOTICES.md).
[Market data permissions](https://www.interactivebrokers.com/support/faq/content/store-save-market-data-locally-1698661958)
are separate. Keep downloads private.

## Reviewing an upgrade

Obtain the Windows installer from [IBKR](https://download2.interactivebrokers.com/installers/tws-api/index.html).
Check its signature and publisher before running it. Use the installation
from that exact file. Stage a candidate in a new directory from the
repository root. Adjust both input paths for your installation.

```powershell
$installer = 'C:\Downloads\tws-api-latest-windows-x64.exe'
./eng/Export-IbkrSource.ps1 -SdkRoot 'C:\TWS API' -Installer $installer -Destination artifacts/ibkr-review
./eng/Test-IbkrSource.ps1 -Root artifacts/ibkr-review -Installer $installer
git diff --no-index external/InteractiveBrokers/client artifacts/ibkr-review/client
```

The exporter reports added, removed and modified paths. It highlights
changes to notices and lines mentioning licensing, copyright, target
frameworks and package references. Review the full diff, including new
files and any omissions. The script checks required files and directory
layout but cannot know which files a new release should contain.

After review, copy the staged metadata and manifest to
`external/InteractiveBrokers`. Replace the upstream directories as units
to account for deleted files. Keep the repository build project and its
settings. Review changes to dependencies and generated code. Update
[central versions](../Directory.Packages.props), lockfiles, provenance
and notices together. Run the [CI steps](../.github/workflows/ci.yml)
and verify a paper import separately.
