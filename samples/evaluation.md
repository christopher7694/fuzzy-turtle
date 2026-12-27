# Held-out evaluation experiment

The lab compares three fixed rules on the training portion of a synthetic
series. It selects the rule with the highest ending equity. Ties follow the
declared order Trend, Breakout, Reversion. The holdout starts flat and may use
earlier closes to calculate its first signal. The split is a zero-based session
index and must leave at least five training sessions and one holdout session.

The benchmark buys one share at the first holdout open when cash after the
reserve covers the price and entry fee. Otherwise it stays in cash. Both
results mark open holdings at the final close and exclude a final liquidation
fee. Each simulated fill costs 1 USD. Excess is the selected rule's ending
equity minus benchmark equity, in USD. The threshold is inclusive.

Run the experiment from the repository root and open the new report locally.

```sh
dotnet run --project src/FuzzyTurtle.Lab --no-restore -- --evaluate samples/evaluation.json evaluation.html
```

Choose the split, threshold and rule set before examining the holdout. Reusing
the holdout to tune rules or thresholds makes it part of the research process.
This small example does not estimate statistical significance, model slippage
or establish readiness for deployment. The trial count covers only the three
fixed rules in this run and excludes earlier experiments.
