# FuzzyTurtle

FuzzyTurtle is a C# console application. It checks startup arguments,
reports dry-run mode and exits. It runs no strategy and makes no broker
connection.

## Run locally

Use a stable .NET SDK compatible with [global.json](global.json). From the
repository root, run

```sh
dotnet restore --locked-mode
dotnet run --project src/FuzzyTurtle --no-restore
```

Dry run is the default and the only supported mode. You can also pass
`--dry-run` explicitly. Any other arguments, including `--live`, produce a
usage message on standard error and exit code 2.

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
