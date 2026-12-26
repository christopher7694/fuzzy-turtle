# Monetary amounts

We use a signed .NET `decimal` with a required [currency](0001-currency.md).
This covers the prices, balances and fractional fees we expect to process.
Revisit the representation if a provider requires more precision or a measured
workload justifies a change.

## Value and identity

A sealed record with two get-only properties keeps equality and hashing tied
to the amount and currency. Revisit generated equality before adding any
other instance state. Five dollars equals 5.00 dollars. Zero dollars and
zero euros are distinct. A missing reference has no monetary meaning.

## Arithmetic

| Expression | Result |
| --- | --- |
| `+a`, `-a` | Money in the original currency |
| `a + b`, `a - b` | Money in the shared currency |
| `a * factor`, `factor * a`, `a / divisor` | Money in the original currency for decimal scalars |
| `a / b` | Decimal ratio of two amounts in the same currency |
| `<`, `<=`, `>`, `>=` | Numeric comparison within one currency |

Cross-currency arithmetic and ordering throw `InvalidOperationException`.
Equality across currencies returns false. There is no automatic conversion.

A fee of 0.0035 USD per share multiplied by 137 shares gives 0.4795 USD.
Settlement rounding belongs to the operation that knows the applicable rule.
Ordinary decimal precision limits still apply. Division can round, and very
small results can round to zero. Overflow and division by zero propagate
the standard decimal exceptions.

Keep the reported amount when deriving a rounded average. For example,
store the cost of 31 USD and the quantity of three shares, then derive the
average as needed. Dividing an amount does not allocate residual cents.
`ToString()` is for diagnostics. Persistence and provider contracts remain
separate concerns.
