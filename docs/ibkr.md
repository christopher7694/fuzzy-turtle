# Interactive Brokers client

Run `dotnet restore --locked-mode` and `dotnet build -c Release --no-restore`
at the repository root. The [solution](../FuzzyTurtle.slnx) compiles the
official TWS API 10.54.01 C# source, including generated Protobuf classes.
No SDK download, installer, code generator or Gateway is needed to build.
See [importing SPY history](../README.md#import-spy-history-from-a-paper-gateway)
for the local paper connection.

## Build checks

The [build project](../external/InteractiveBrokers/CSharpAPI.csproj) uses
the repository's .NET 11 target and locked Google.Protobuf 3.36.2 package.
The original multi-target project in `client/` is kept for reference.
Build and CodeQL compile the same solution. The upstream project treats
warnings as errors and has its own build and editor settings. Formatting
excludes the original client files so updates can be compared byte for byte.
The offline tests exercise CSV conversion. Stryker targets the replay
application. CI never connects to a broker.

## Source provenance

The Windows installer from [IBKR's download page](https://download2.interactivebrokers.com/installers/tws-api/index.html)
was signed by Interactive Brokers Group, Inc. The release channel can
change. For 1054.01 the SHA-256 of `tws-api-latest-windows-x64.exe` was
`57213207015F1D7F916CBD3435D22CCBB764931214BD8ECA6AEF323CCEE2C213`.

[IBKR announced GPL licensing from 10.49](https://www.interactivebrokers.com/docs/tws-api/changelog/2026/8/3).
See [third-party notices](../THIRD-PARTY-NOTICES.md).
[Market data permissions](https://www.interactivebrokers.com/support/faq/content/store-save-market-data-locally-1698661958)
are separate. Keep downloads private.

## Reviewing an upgrade

Verify the signature, release, installer hash, source headers and notices
before importing. From the repository root, stage the source from an
authorized Windows installation in a new directory.

```powershell
./eng/Export-IbkrSource.ps1 -SdkRoot 'C:\TWS API' -Destination artifacts/ibkr-review
git diff --no-index external/InteractiveBrokers/client artifacts/ibkr-review/client
```

Compare every exported path with its counterpart under
`external/InteractiveBrokers`. Replace the upstream directories as units
to account for deleted files. Keep the repository build project and its
settings. Review changes to dependencies and generated code. Update
[central versions](../Directory.Packages.props), lockfiles, provenance
and notices together. Run the [CI steps](../.github/workflows/ci.yml)
and verify a paper import separately.
