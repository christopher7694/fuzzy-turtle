# Shared vocabulary

These terms connect the [design principles](principles.md) to the
[use cases](use-cases.md).

## Market information and decisions

| Term | Meaning |
| --- | --- |
| Observation | One input to a calculation. For a series of bar closes, each close counts once. |
| Indicator | A calculation that produces one or more values from observations. An exponential moving average (EMA) produces one value once initialized. |
| Feature | A measurable input to a decision, such as the difference between two indicator values. |
| Signal | A pattern or condition a strategy recognizes internally. Its meaning depends on the strategy. |
| EMA crossover | A change from the fast EMA being strictly below the slow EMA to strictly above it, or vice versa. Equal values preserve the last known side. |
| Strategy | Logic that interprets information and decides which trades to propose or revise. |
| Warm-up | Processing earlier observations to establish an indicator's state before evaluating new observations. |

## Trading

| Term | Meaning |
| --- | --- |
| Trade intent | The strategy's proposal for entering, managing and exiting one trade. |
| Trade | A proposed entry and its associated activity, tracked under one identity through rejection, cancellation or closure. |
| Order | An instruction to a broker to buy or sell under specified conditions. A trade can involve several orders. |
| Fill | Execution of all or part of an order. |
| Position | The quantity currently held in an instrument. Several trades can contribute to one position. |
| Flat | Holding zero units of an instrument within the stated scope, such as a strategy or account. |

## Capital and risk

| Term | Meaning |
| --- | --- |
| Capital | Resources available to fund positions. |
| Market value | What a holding is worth at a specified market price. |
| Risk budget | The risk a strategy may take under a stated measure and time horizon. |
| Planned loss | Loss if the intended exit occurs on the assumed terms. |
| Stress loss | Estimated loss under a specified adverse scenario. |
| Maximum loss | Upper bound on loss under explicit assumptions. A stress scenario alone establishes no such bound. |
| Loss limit | Threshold for intervention, measured from a specified baseline. Actual losses can exceed it. |
| Drawdown | Decline in value from a previous peak. |

## Decisions and execution

| Term | Meaning |
| --- | --- |
| Dry run | Evaluation that cannot submit, change or cancel live orders. |
| Idempotency | Repeating the same request has the same effect as processing it once. |
| Reconciliation | Comparing intended and observed state to identify differences and decide what action is safe. |
| Event time | When something happened. |
| Observation time | When the runner learned about it. |
| Backfill | Historical information supplied after a gap. |

## Market bars

| Term | Meaning |
| --- | --- |
| Bar | A summary of reported trading activity for one symbol, including available prices and volume. Each bar carries its symbol and both timestamps. Its interval includes the start and excludes the end. |
| Completed bar | A bar whose interval has ended. Some fields may still be missing or subject to correction. |
| Empty interval | A period with confirmed zero trades and zero volume for the symbol within the feed's coverage. It has no trade prices. |
| Data gap | An interval for which expected information is missing or incomplete. Trading activity may be unknown. |
