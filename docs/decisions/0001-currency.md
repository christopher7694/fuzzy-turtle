# Currency identity

Accepted for FuzzyTurtle.Finance.Primitives on .NET 11.

A currency identifies a monetary denomination. Its permanent canonical code is the
only public instance property. A balance of zero still has a denomination. USD,
USDT and USDC remain distinct even when a valuation assigns them equal prices.

## Recognized denominations

| Group | Canonical codes | Reason for inclusion |
| --- | --- | --- |
| G10 foreign exchange | AUD CAD CHF EUR GBP JPY NOK NZD SEK USD | Trading and reporting across the major FX crosses |
| Digital currencies | BTC ETH USDC USDT | Digital asset balances, fees and quotes |
| Precious metals | XAG XAU | Reporting in troy ounces of silver or gold |
| Historical | DEM | Preserve Deutsche Mark records independently of EUR |

These groups explain the selection. Recognition says nothing about a venue's
support for settlement or whether a currency was in circulation on a given date.
A gold futures contract, a physical quantity and an XAU valuation have distinct roles.

## Construction and equality

A sealed class with a private constructor lets the library share one immutable
instance per code. A struct would have an unavoidable default instance. Here
`null` means absence, and callers requiring a currency must reject it at runtime
even with nullable warnings enabled. There is no fallback denomination.

Equality and hashing use ordinal code comparison. Object identity, display
names, providers and time have no effect. Persist the code, never a hash or
a position in `Currency.All`. The list is read-only and ordered by ordinal code.
Currency has no financial ordering or implicit conversions.

## Input boundary

`Parse` throws `ArgumentNullException` for null and `FormatException` for any
other unrecognized input. `TryParse` returns false and null on either failure.
Both accept only an exact member of the closed set. This avoids maintaining
a second grammar that might reject a valid code such as USDT.

Provider adapters own alias resolution and any permitted normalization. For
example, an adapter may map XBT to BTC when its provider contract says so.
The adapter can preserve the original identifier, mapping version and record
identifier for audit. The primitive has no logging or external lookups.

## Changing the set

Add a shared property and include it in `All` in ordinal order. Update the
independent expected codes in the tests and document why the denomination
belongs here. Review for collisions before merging. Never reassign an existing
code, even after a denomination leaves circulation. A provider changing its
spelling only requires a mapping change.

Metadata, formatting, rounding, conversion and serializer integrations are
deferred until an operation needs them. A change to a settlement rule must
leave historical currency identity intact.
