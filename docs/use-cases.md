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

## Distinguish inactivity from missing data

The feed confirms no trades for one minute, then disconnects for the next.
The strategy sees zero volume for the first minute and unknown volume for
the second. Neither minute supplies a closing price to the EMA.

## Evaluate a bar with a missing close

A completed bar has an open, high and low but no reported close. The
strategy can inspect the available prices and identify the missing close.
A closing-price EMA receives no observation from that bar.

## Derive two observations from one bar

A strategy uses the closing price for one indicator and the midpoint of the
high and low for another. For a bar with a high of 106, a low of 100 and a
close of 105, the indicators receive 105 and 103 respectively, whether the
bar comes from history or a live feed.

## Establish a baseline without proposing a trade

The EMA strategy finishes warm-up with the fast average above the slow
average. It proposes no trade on startup. If warm-up establishes no strict
relationship, the first unequal pair establishes the baseline silently.

## Distinguish a touch from a crossover

The fast EMA starts below the slow EMA and equals it for two completed bars.
Returning below leaves the strategy on the same side. Moving above instead
counts as one crossover, even if the fast EMA stays above for several bars.

## Ignore a crossover that disappears before the close

The fast EMA starts below the slow EMA. While the bar forms, provisional
prices would put it above the slow EMA, but it finishes below. The EMA
strategy updates each average once using the completed bar and proposes
no trade.

## Replay a market order without using the triggering close as its fill

A completed bar prompts a market order for ten shares. The simulator uses
the following bar to estimate the fill. If the input ends first, the order
remains pending and the share count stays unchanged.

## Run across a closed session

The paper runner starts on a weekend, reports the closed market and waits.
It buys one share during the next regular session. After an overnight
Gateway restart, it confirms the holding before proposing the exit in the
following session. Reconnecting never creates a second entry.

## Distinguish an account adjustment from a trade

An external adjustment changes account equity between two observations.
The runner records both values. It calculates the strategy's realized
result from its fills and reports any position mismatch separately.
