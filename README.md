# FuzzyTurtle

[`FuzzyTurtle.Finance.Primitives`](src/FuzzyTurtle.Finance.Primitives/Currency.cs)
defines 17 [canonical currency identities](docs/decisions/0001-currency.md).
Use `Currency.USD` for a known value or `Currency.TryParse(input, out var currency)`
for an exact code. Only use the result when parsing succeeds.

[`Money`](src/FuzzyTurtle.Finance.Primitives/Money.cs) pairs a decimal amount
with a currency. See the [arithmetic rules](docs/decisions/0002-money.md).

```csharp
Money fee = 137 * new Money(0.0035m, Currency.USD);
Money net = new Money(100m, Currency.USD) - fee; // 99.5205 USD
```

## Run an offline experiment

With the SDK selected by [global.json](global.json), run these commands
from the repository root. Choose a new output filename for each experiment.

```sh
dotnet restore --locked-mode
dotnet run --project src/FuzzyTurtle.Lab --no-restore -- samples/day.json replay.html
```

Open `replay.html` locally. It contains the quotes, decisions, fills and
ending positions for three runs on the same synthetic data. The first two
runs finish with the same equity. Compare Slice's approval and fills to
see why an extra 100 USD in reserves changes the decision without changing
the result.

Edit a copy of [day.json](samples/day.json) to try other settings. See the
[experiment guide](samples/README.md) for units, timing and assumptions.

For a multi-session comparison of trend, breakout and mean reversion, run
the following command and open `strategies.html`.

```sh
dotnet run --project src/FuzzyTurtle.Lab --no-restore -- --rules samples/rules.json strategies.html
```

See [the strategy example](samples/rules.md) for the rules and assumptions.
The [decision window experiment](samples/decision-windows.md) tests concurrent
requests, a cutoff and resubmission after cash becomes available.
The [held-out evaluation experiment](samples/evaluation.md) compares a rule
selected on training data with a benchmark on a separate interval.

## Verification

With a stable SDK compatible with [global.json](global.json), run these commands from the repository root.

```sh
dotnet build
dotnet format --verify-no-changes --no-restore
dotnet test --no-build
```

To collect code coverage under `artifacts/test`, run

```sh
dotnet test --coverage --coverage-output-format cobertura
```

CI runs [Stryker](stryker-config.json) at the Complete mutation level after
the tests pass. A mutation score below 100% fails the build. To run the
same check locally and inspect the HTML and JSON reports under
`artifacts/stryker/reports`, run

```sh
dotnet tool restore
dotnet stryker --output artifacts/stryker --skip-version-check
```

After changing dependencies in `Directory.Packages.props`, run
`dotnet restore --force-evaluate -p:RestoreLockedMode=false` and review
the resulting `packages.lock.json` changes before committing them.
