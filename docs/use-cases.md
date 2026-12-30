# Use cases

Use these scenarios to check a design against the [principles](principles.md)
and [shared vocabulary](glossary.md). Each describes an observable outcome
when the scenario applies. Inclusion here makes no delivery commitment.

## Inspect a trade safely

An operator starts the runner with default settings. They can inspect a
proposal and its risk assessment without submitting, changing or cancelling
any live order.

## Distinguish a retry from another entry

A strategy repeats a request after a timeout. The runner associates it with
the original trade and checks the broker outcome before retrying. A deliberate
second entry with its own identity can proceed through a separate review.

## Explain an account-level rejection

A trade fits the strategy's budget but would breach an account concentration
limit. The runner declines the trade and explains which limit prevented it,
so the strategy can reconsider.

## Distinguish profit from remaining risk

A holding doubles in value. An operator can see how a fall to zero would
affect both the gain since entry and the loss measured from today's price.
The assessment identifies which measure the account policy uses.

## Review a changed proposal

An operator approves a limit order. If the proposed price changes before
submission, the old approval cannot authorize the revised order.

## Cancel the unfilled remainder

An entry fills 60 of 100 shares before the strategy requests cancellation.
The runner accounts for any further fills while cancellation is pending and
checks that protection covers the final filled quantity.

## Resume after an interruption

The runner finds an open position and a gap in market data. It reports the
gap and reconciles the position before acting. If ownership remains unclear,
it flags the position for review and leaves it alone.

## Reconsider late information

The strategy receives missing bars after live updates have resumed. It can
revise its current intent or leave it unchanged without submitting trades
for past opportunities.

## Evaluate the first observation after warm-up

A strategy reads the averages calculated from history without advancing
either indicator. It can compare them with the averages after the first new
observation to determine whether a crossover occurred.

## Explain an uneventful session

An operator sees no orders. They can distinguish a strategy that evaluated
the data and proposed nothing from one that stopped receiving data or failed
to evaluate it.
