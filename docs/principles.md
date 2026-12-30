# Design principles

Use these principles to evaluate a change and explain its trade-offs.
The [glossary](glossary.md) defines the terms. The [use cases](use-cases.md)
illustrate outcomes worth testing. These documents leave scope and sequencing open.

## Keep the solution small

Separate responsibilities when they answer different questions. Keep them
together in one application for as long as that makes the work easier to
understand and test.

## Preserve the strategy's intent

A strategy proposes a trade, including the conditions for entering, managing
and exiting it. Changing the quantity, price or protection can change the
trade's purpose. Decline unacceptable terms rather than silently rewriting them.

## Judge risk independently

A strategy decides how to use its risk budget. Account policy can decline a
proposal because it sees commitments and concentrations beyond that strategy's
view. Explain the decision so the strategy can reconsider.

## Name the loss being measured

State the reference point, time horizon and assumptions behind a risk estimate.
Distinguish a planned exit from a guaranteed limit on loss.

## Coordinate decisions across the account

One authority accounts for positions and outstanding orders before committing
more resources. Otherwise, independent decisions can spend the same available
capital twice.

## Default to dry runs

Evaluate proposals and report what would happen without changing live orders.
Live execution requires explicit authorization, and any required approval
applies only to the terms reviewed.

## Make repeated requests safe

Identify each trade independently of its terms. A retry refers to the same
trade, while two deliberate entries can have identical terms.

## Reconcile before acting again

Compare the approved trade with broker records, including partial fills and
pending cancellations. When the outcome is uncertain, resolve it before
taking an action that could duplicate the trade or remove protection.

## Let the strategy interpret new information

Tell the strategy what happened, when it became known and where data is
missing. The strategy decides whether to revise its intent. Silence leaves
existing instructions unchanged.

## Separate historical context from new observations

History establishes the context for a decision. The strategy determines
whether that context alone warrants action or whether to wait for new data.

## Keep indicators independent of data sources

The caller selects and orders observations. Applying the same calculation
to the same sequence should give the same result whether the observations
arrive as history or one at a time.

## Make decisions explainable

Preserve enough evidence to trace a decision from its inputs through risk
checks, approval and execution. An operator should also be able to explain
why nothing happened without exposing credentials or sensitive account data.

## Preserve what the market data tells us

Report confirmed inactivity to the strategy. A missing bar alone cannot
establish zero trades or zero volume. Preserve the fields a source reports
and leave missing values unknown. Reject contradictory measurements even
when some fields are missing.

## Let the strategy choose indicator inputs

Give a strategy that uses bars the whole bar so it can choose or derive
the input each indicator needs. Use the same selection rule for a given
indicator during warm-up and subsequent updates.

## Keep trading rules within the strategy

Each indicator returns the values its calculation requires. The strategy
interprets those values and proposes a trade or leaves its instructions
unchanged. Other components can evaluate the proposal without knowing how
the strategy interprets a signal.
