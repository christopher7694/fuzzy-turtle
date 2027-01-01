using System.Globalization;

namespace FuzzyTurtle.Paper;

internal sealed record Pending(int Id, string Reference, DateTimeOffset Sent, bool CancelRequested = false);
internal sealed record Ledger(string Account, int Contract, DateOnly LastSession = default, decimal? Cost = null,
    Pending? Pending = null, decimal Gross = 0, decimal Peak = 0, decimal Drawdown = 0, decimal? Equity = null);

internal sealed record Snapshot(string Account, int Contract, DateTimeOffset Now, string Hours,
    decimal Position, decimal Equity, bool OtherExposure, bool Open, bool Own, decimal? Fill, decimal Filled, bool Cancelled = false);

internal enum ActionKind
{
    Wait, Submit, Cancel
}

internal sealed record Decision(Ledger State, string Reason, ActionKind Action = ActionKind.Wait);

internal static class Cycle
{
    private static readonly TimeZoneInfo Eastern = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    internal static Decision Evaluate(Ledger state, Snapshot view)
    {
        if (state.Account != view.Account || state.Contract != view.Contract)
        {
            return new(state, "Paused. Account or contract changed.");
        }

        state = state with
        {
            Equity = view.Equity
        };
        if (view.OtherExposure || (view.Open && !view.Own))
        {
            return new(state, "Paused. Unexpected position or order.");
        }

        if (state.Pending is { } pending)
        {
            return Reconcile(state, pending, view);
        }

        if (view.Open || view.Position != (state.Cost.HasValue ? 1 : 0))
        {
            return new(state, "Paused. Position or order disagrees with journal.");
        }

        DateTime local = TimeZoneInfo.ConvertTime(view.Now, Eastern).DateTime;
        if (!InSession(local, view.Hours))
        {
            return new(state, "Outside regular trading window.");
        }

        bool handled = DateOnly.FromDateTime(local) <= state.LastSession;
        return handled
            ? new(state, "Session already handled.")
            : new(state, state.Cost.HasValue ? "Sell one SPY." : "Buy one SPY.", ActionKind.Submit);
    }

    internal static Ledger Reserve(Ledger state, DateTimeOffset now, int id)
    {
        return state with
        {
            LastSession = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, Eastern).DateTime),
            Pending = new(id, Guid.NewGuid().ToString("N"), now)
        };
    }

    private static Decision Reconcile(Ledger state, Pending pending, Snapshot view)
    {
        if (view.Open)
        {
            return !pending.CancelRequested && view.Now - pending.Sent >= TimeSpan.FromMinutes(2)
                ? new(state, "Cancel outstanding remainder.", ActionKind.Cancel)
                : new(state, "Awaiting terminal order status.");
        }

        bool selling = state.Cost.HasValue;
        if (view.Cancelled && view.Filled == 0 && view.Position == (selling ? 1 : 0))
        {
            return new(state with
            {
                Pending = null
            }, "Confirmed unfilled cancellation.");
        }

        if (view.Fill is not > 0 || view.Filled != 1 || view.Position != (selling ? 0 : 1))
        {
            return new(state, "Paused. Submission unresolved. Check executions and position.");
        }

        decimal gross = state.Gross + (selling ? view.Fill.Value - state.Cost!.Value : 0);
        decimal peak = Math.Max(state.Peak, gross);
        return new(state with
        {
            Pending = null,
            Cost = selling ? null : view.Fill,
            Gross = gross,
            Peak = peak,
            Drawdown = Math.Max(state.Drawdown, peak - gross)
        }, "Confirmed fill and position.");
    }

    private static bool InSession(DateTime local, string hours)
    {
        string date = local.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        string? entry = hours.Split(';').SingleOrDefault(item => item.StartsWith(date + ":", StringComparison.Ordinal));
        if (entry == date + ":CLOSED")
        {
            return false;
        }

        string[] parts = entry?.Split('-') ?? [];
        if (parts.Length != 2 || !parts[1].StartsWith(date + ":", StringComparison.Ordinal))
        {
            throw new InvalidDataException("Missing or ambiguous regular hours.");
        }

        DateTime start = DateTime.ParseExact(parts[0], "yyyyMMdd:HHmm", CultureInfo.InvariantCulture);
        DateTime end = DateTime.ParseExact(parts[1], "yyyyMMdd:HHmm", CultureInfo.InvariantCulture);
        return start <= local && local < end.AddMinutes(-5);
    }
}
