# Decision window experiment

The offline lab compares three requests against 1,000 USD of cash. Each
request includes a 1 USD fee. Rank requires 601 USD, Slice requires 301 USD,
and Timer requires 351 USD. With the priorities in the test, Rank and Slice
are approved. Timer is denied with 98 USD available.

The experiment collects proposals through an inclusive cutoff measured in
synthetic ticks. It orders on-time proposals by priority, then by owner using
ordinal comparison. A proposal after the cutoff is returned as late and does
not reserve cash. Duplicate owners in one window are rejected before any
cash is reserved.

Denied requests are not queued. The test releases an unfilled reservation,
checks that the cash remains available, then submits the denied request in a
new window. This policy is a candidate for comparison in the lab. It does not
define a live trading policy.

Run the examples from the repository root after restoring dependencies.

```sh
dotnet test tests/FuzzyTurtle.Lab.Tests --filter FullyQualifiedName~DecisionWindowTests
```
