# Strategy comparison

Run the command in the [README](../README.md#run-an-offline-experiment).
Edit a copy of [rules.json](rules.json) to change the starting cash, reserve
or daily open and close prices. Choose a new output filename each time.
The report compares each rule alone with all three in one account. Expand
each run to inspect decisions and fills.
The summary includes total fees and maximum drawdown in USD and percent.
The expanded run includes equity at each close, starting with the initial cash.
Drawdown measures the decline from the running peak. The largest USD and
percentage declines can occur at different times. Intraday moves and final
liquidation costs are excluded.

## Rules

Each rule holds at most one share of the same synthetic instrument.

- Trend holds when the latest close exceeds the average of the last three
  closes, including that close.
- Breakout enters when the latest close exceeds the highest of the preceding
  three closes. It exits when the close falls below the lowest of those three.
- Reversion holds when the latest close is below the three-close average
  and exits when it reaches or exceeds the average.

The first three closes provide history. A decision after the fourth close
can first trade at the fifth open. Exits release cash before entries.
Entries compete in the order Trend, Breakout, Reversion. An unaffordable
entry is skipped and reconsidered at the next close. The reserve stays
in cash. Each buy and sell costs 1 USD. Open holdings use the final close
for valuation. No order is placed after the final close.

This example uses full fills at the next open, immediate settlement and
fictional prices. It has no spread, slippage, shorting or borrowing. The
sample is for exploring behavior and shared capital. It provides no
evidence of strategy profitability.
