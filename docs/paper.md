# Run the SPY paper cycle

Use a dedicated IB Gateway **paper** session on localhost port 4002 with
one DU account, USD reporting, no other positions or orders, and client
ID 1729 free. Verify the session in Gateway. Keep other trading tools and
manual activity out of this account. A snapshot cannot prevent a competing
order between the last check and submission.

Build with `dotnet restore --locked-mode` and `dotnet build -c Release --no-restore`.
From the repository root in PowerShell, inspect the account first.

```powershell
$paper = 'artifacts/bin/FuzzyTurtle.Paper/release/FuzzyTurtle.Paper.exe'
& $paper --once
```

With no arguments the runner observes continuously. Both observation modes
record broker evidence and reconcile existing state. Neither can submit or
cancel orders. The first complete snapshot pins the account and contract.

## Enable paper orders

Confirm that Gateway allows paper API orders. Start one instance.

```powershell
& $paper --execute-paper
```

During SPY regular hours the runner submits one SMART-routed DAY market
order for one share. It buys when flat and sells in the next eligible
session after a confirmed buy. It repeats on subsequent sessions. It uses
Gateway time and the contract's liquid hours in New York, excluding the
last five minutes. A missed session creates no catch-up orders. The rule
needs no price feed or historical bars. A market order has no price limit.

The runner opens a fresh connection each minute after the previous check
finishes. Each attempt has a 40-second timeout. It waits for position,
open-order, execution, contract and equity records before deciding. Missing
hours or an incomplete snapshot prevent submission. Gateway outages and
login interruptions require no runner restart. Restore Gateway access if it
requires manual authentication. The runner does not start Gateway or sign in.

## Watch and stop

In a second shell using the same executable, use these switches.

| Switch | Effect |
| --- | --- |
| `--watch` | Show the last ten events and follow new ones. Ctrl+C closes only the viewer. |
| `--status` | Show the last ten events and exit. Check the UTC timestamp for freshness. |
| `--history` | Print the event history, including failures and recoveries. |
| `--stop` | Request a stop. Check for the stopped event. |

Stopping leaves existing orders and holdings at the broker. Inspect them
in Gateway. Restart with the same user profile and the intended mode.
There is no automatic launch after a reboot.

The journal is `FuzzyTurtle/paper/cycle.jsonl` under local application data
(`%LOCALAPPDATA%` on Windows). It contains sensitive account and order data.
Keep it private. One writer holds a lock. The journal grows with each poll.
Do not delete, edit or rotate it while relying on its order history.

The viewer reports position, orders, account equity and gross realized USD
profit or loss from matched fills before fees. Maximum drawdown measures
the largest decline from a prior peak of that realized total starting at
zero. Open-position losses and fees are excluded. An equity change of at
least 50% flags a possible external adjustment. Equity does not determine
quantity or strategy profit.

## Recovery checks

The runner flushes the session, broker order ID and unique order reference
before submission. After a lost response it checks the same intent against
executions and positions. An owned order still open after two minutes gets
one cancellation request. The runner checks for a fill during cancellation
or an unfilled cancellation. A partial fill without an open remainder,
missing execution history or an unidentified outcome requires investigation.
The runner keeps checking and never blindly resends. A mismatched position
or unknown open order blocks trading while the mismatch persists.

For a supervised test, start outside market hours and check that the viewer
shows a closed session. Interrupt Gateway, check for failed polls, then
restore it and look for a fresh snapshot. Restart the runner after a fill,
verify the holding against Gateway and check that no second entry occurs.
Compare the next session's exit and recorded fill to Gateway. If evidence
is missing, stop the runner and review the journal and broker records
before taking any manual action.
