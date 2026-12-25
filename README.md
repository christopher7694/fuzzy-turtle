# FuzzyTurtle

With a stable SDK compatible with [global.json](global.json), run these commands from the repository root.

```sh
dotnet build
dotnet format --verify-no-changes --no-restore
dotnet test --no-build
```

After changing dependencies in `Directory.Packages.props`, run
`dotnet restore --force-evaluate -p:RestoreLockedMode=false` and review
the resulting `packages.lock.json` changes before committing them.
