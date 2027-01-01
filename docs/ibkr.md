# Build the IBKR importer

The [importer](../src/FuzzyTurtle.InteractiveBrokers) requires the official
Windows TWS API 10.45.01. Building and verifying it needs no Gateway,
broker credentials or market data.

## Licensing

The [repository license](../LICENSE) covers FuzzyTurtle's own code.
Obtain the SDK separately from [IBKR](https://interactivebrokers.github.io/)
and review the agreement that applies to your use. IBKR describes a
[non-commercial license and a commercial license available on request](https://www.interactivebrokers.com/support/faq/content/tws-api-free-download-29091390).

The 10.45.01 Windows MSI displays the Common Public License 1.0. The
headers in the same release's `EClient.cs` and `DefaultEWrapper.cs` refer
to IBKR's non-commercial or commercial license. We have no confirmation
that the installer text allows redistribution or use on hosted runners.
Check with IBKR before either use. See also IBKR's
[third-party integration guidance](https://www.interactivebrokers.com/docs/third-party-integrations/prospective-third-party-integrations).

Keep the SDK and importer build outputs private. The output directory
contains a copy of the SDK DLL. Never publish it as a CI artifact, package
or shared cache. [Market data permissions](https://www.interactivebrokers.com/support/faq/content/store-save-market-data-locally-1698661958)
are separate. Use synthetic data in tests.

## Local setup

Use PowerShell 7.4 or newer and the .NET SDK selected by
[global.json](../global.json). Start at the repository root. Use an
authorized Windows installation of **10.45.01**. If the download page
offers a different release, request the pinned version from IBKR or
review an SDK upgrade. [IBKR's distribution guidance](https://www.interactivebrokers.com/docs/excel/activex/downloads/api-download)
warns against third-party repackaging.

Set `TwsApiRoot` in the following command to the installation directory
that contains `source`. Run this step once per checkout.

```powershell
$project = "src/FuzzyTurtle.InteractiveBrokers/FuzzyTurtle.InteractiveBrokers.csproj"
dotnet msbuild $project -t:InstallTwsApi "-p:TwsApiRoot=C:\TWS API"
```

The target checks the SHA-256 of
`source/CSharpClient/client/bin/Release/net8.0/CSharpAPI.dll` before copying
that one file to the ignored `external/InteractiveBrokers/10.45.01/`
directory. Every importer build checks the DLL again before resolving
references. A missing file produces `IBKR001`. An unexpected hash produces
`IBKR002`. Check the release and target framework before reinstalling.

Build and verify the importer with the following command.

```powershell
pwsh -NoProfile -File eng/Test-IbkrBuild.ps1
```

After a successful build, see [importing SPY history](../README.md#import-spy-history-from-a-paper-gateway).

## Build checks

The [public workflow](../.github/workflows/ci.yml) runs the offline
solution, including the importer's CSV conversion tests. It also runs
[the build checks](../eng/Test-IbkrBuild.ps1) with `-PublicChecksOnly`.
They restore the importer's locked packages and check that a missing
DLL and a substitute file each stop compilation for the expected reason.
Public CI and CodeQL do not compile the Gateway client.

For a full build on a trusted, licensed CI machine, provision the verified
DLL in a private, read-only directory. Set `TwsApiDirectory` to the
directory containing the DLL and run the same script without the switch.
For example, on a Windows runner with a preinstalled SDK, run

```powershell
$env:TwsApiDirectory = "C:\TWS API\source\CSharpClient\client\bin\Release\net8.0"
pwsh -NoProfile -File eng/Test-IbkrBuild.ps1
```

This runs the rejection checks, compiles the Release importer and checks
formatting. Use only reviewed revisions on that machine. An untrusted PR
can change build steps and read any SDK files the runner can access.

## Upgrades

Verify the new installer publisher and license. Compare the C# target
framework and Protobuf dependency with the official `CSharpAPI.csproj`.
Compute the DLL hash with `Get-FileHash -Algorithm SHA256`. Review the
version, path and hash together in the [importer project](../src/FuzzyTurtle.InteractiveBrokers/FuzzyTurtle.InteractiveBrokers.csproj).
Manage Google.Protobuf in [Directory.Packages.props](../Directory.Packages.props).
For an intentional package change, run

```powershell
dotnet restore src/FuzzyTurtle.InteractiveBrokers --force-evaluate -p:RestoreLockedMode=false
```

Review the importer lockfile, repeat local setup and run both the
offline and full importer checks.
