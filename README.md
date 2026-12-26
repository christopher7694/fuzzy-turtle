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

## Verification

With a stable SDK compatible with [global.json](global.json), run these commands from the repository root.

```sh
dotnet build
dotnet format --verify-no-changes --no-restore
dotnet test --no-build
```

Run the [primitive tests](tests/FuzzyTurtle.Finance.Primitives.Tests)
with coverage and check whether they detect changes introduced by Stryker.
The reports go under `artifacts/test` and `artifacts/stryker`.

```sh
dotnet test --coverage --coverage-output-format cobertura
dotnet tool restore
dotnet stryker --test-runner mtp --target-framework net11.0 --output artifacts/stryker --reporter cleartext --reporter json
```

After changing dependencies in `Directory.Packages.props`, run
`dotnet restore --force-evaluate -p:RestoreLockedMode=false` and review
the resulting `packages.lock.json` changes before committing them.
