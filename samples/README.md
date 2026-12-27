# Compare three strategies on one account

Start with the [offline experiment](../README.md#run-an-offline-experiment).
The report uses fictional USD and two symbols, X and Y. Each row in
`Cases` starts a fresh account. The rows in `History` are shared across
cases. The lab reads a local JSON file and creates a self-contained HTML
report. It has no connection to a broker or data provider.

## Read the example

| Run | Starting cash | Protected reserve | Ending cash | Shares held | Equity | Gain |
| --- | ---: | ---: | ---: | --- | ---: | ---: |
| 1 | 1,000 | 0 | 449.40 | 55 X | 1,010.40 | 10.40 |
| 2 | 1,000 | 100 | 449.40 | 55 X | 1,010.40 | 10.40 |
| 3 | 1,000 | 100 | 491.40 | 50 X | 1,001.40 | 1.40 |

Run 1 reserves 601 for Rank and 301 for Slice. Only 98 remains for Timer,
which needs 351. Rank buys 20 X at 9.98 and 35 X at 10.00, paying one
dollar in fees. Slice receives no shares because Rank uses all the size
available at or below their common limit. The last quote values 55 X at
10.20 each. The account has 449.40 in cash and 561 in securities.

Run 2 protects 100. After Rank, only 299 is available, two dollars short
of funding Slice. Try a reserve of 98 and then 98.01 to find the boundary.

Run 3 reduces the first two orders so all three fit. Timer buys 10 Y at
minute 2 and 20 more at minute 4. Its five-minute clock starts at minute 2.
At minute 7 it cancels the remaining five and sells 30 Y at 9.75. After
both fees, Timer loses 7. Try a six-minute hold. There is no observation at
or after minute 8. The last ask now fills the remaining five at 9.76, so
Timer ends with 35 shares valued at 9.75. Equity is 1,002.35.

Expand **Follow orders and cash through the replay** in each run. For
example, in run 1 at minute 2 Rank takes all 20 shares on offer. Slice
waits with 301 still committed. The two orders release their remaining
commitments independently when the replay ends.

## Bring your own local example

Keep the spelling and capitalization in [day.json](day.json). Supply at
least one case. Use ordinary decimal numbers for USD and whole numbers for
shares and minutes. For repeatable comparisons keep amounts within .NET
decimal precision and retain the input file and code revision.

- `Cash` is the starting balance. `Reserve` stays in the account but cannot
  fund requests. Both must be nonnegative and the reserve cannot exceed cash.
- `Rank`, `Slice` and `Timer` specify requested shares. Zero disables that
  rule. Requests compete in that order. A denied request is never retried.
- `HoldMinutes` must be a positive integer, even if Timer is disabled.
- Supply at least three complete observations in strictly increasing
  nonnegative `Minute` order. Use elapsed minutes from one common origin.
  Each row represents newly available quotes for both X and Y. Align
  observations by availability before supplying the file.
- Each quote has a `Bid` of at least 1 USD, an `Ask` at least as high as
  the bid and a nonnegative `Size` in shares offered at the ask. The bid
  floor keeps a one-share sale large enough to cover the example fee.

## Limits of the simulation

Rank compares the second ask divided by the first for each symbol, choosing
X on a tie. Slice requests X and Timer requests Y. Each submits at most
one buy at the second observation's ask. Starting at the third observation,
buys fill at eligible asks, sharing each row's available size. Unused size
does not carry forward. Size represents fresh supply, so repeating an
unchanged quote can overstate liquidity.

Timer exits at the first observation at or after its deadline. It assumes
immediate cancellation of the unfilled entry and sufficient bid liquidity
for the whole sale. Each order costs 1 USD on its first fill. Settlement
is immediate. Open shares stay open at the end. Their marks exclude any
future selling costs. A positive gain in one short example says little
about a rule's performance over time.
