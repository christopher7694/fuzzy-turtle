using System.Text;
using static System.FormattableString;

namespace FuzzyTurtle.Lab;

internal static class Page
{
    private const string Header = """
        <!doctype html>
        <html lang="en"><head><meta charset="utf-8">
        <meta name="viewport" content="width=device-width,initial-scale=1">
        <title>Portfolio replay | FuzzyTurtle</title>
        <style>
        *{box-sizing:border-box}body{margin:0;background:#f5f5ef;color:#162e33;font:16px/1.55 system-ui,sans-serif}
        main,header div{max-width:1060px;margin:auto;padding:32px}
        header{background:#103a3d;color:#fff}header small{color:#94e1c3}
        h1,h2{letter-spacing:-.035em;line-height:1.2;margin:.4em 0}h1{font-size:clamp(32px,5vw,52px)}
        h2{font-size:26px}h3{font-size:16px;margin:24px 0 6px}
        small{font-weight:700;letter-spacing:.1em;text-transform:uppercase;color:#47636a}
        section{background:white;border:1px solid #d7dfdb;border-radius:12px;padding:22px;margin:24px 0}
        article{overflow:auto}table{border-collapse:collapse;width:100%;font-variant-numeric:tabular-nums}
        th,td{text-align:right;white-space:nowrap;padding:10px 12px;border-bottom:1px solid #e2e9e6}
        th{background:#e6f0ec;color:#395651;font-size:13px}td:first-child,th:first-child{text-align:left}
        a,b{color:#006449}a{text-underline-offset:3px}strong{color:#9d3917}
        p{max-width:78ch}summary{cursor:pointer;font-weight:650}summary:hover{color:#006449}
        @media(max-width:700px){main,header div{padding:16px}section{padding:12px}td,th{padding:8px}}
        @media print{section{break-inside:avoid}main{padding:0}article{overflow:visible}body{font-size:12px}}
        </style></head><body><header id="top"><div><small>FuzzyTurtle &nbsp; / &nbsp; Offline lab</small>
        <h1>Portfolio replay</h1>Simulated USD &middot; Whole shares &middot; One decision window</div></header><main>
        <small>Compare runs</small>
        <h2>Where did the cash go?</h2>
        <p>Each run starts fresh on the same quotes. Equity includes reserved cash and open shares at the final bid.
        Select a run to inspect its decisions.</p>
        <article><table><tr><th>Run</th><th>Start</th><th>Reserve</th><th>Cash left</th><th>Holdings</th><th>Fees</th><th>Equity</th><th>Net gain</th></tr>
        """;

    internal static string Build(Experiment experiment, List<Report> reports)
    {
        StringBuilder html = new(Header);
        for (int i = 0; i < reports.Count; i++)
        {
            Report report = reports[i];
            Settings s = experiment.Cases[i];
            decimal fees = report.Trades.Sum(t => t.Fee);
            html.Append(Invariant($"""
                <tr><td><a href="#run{i}">Run {i + 1}</a></td><td>{s.Cash}</td><td>{s.Reserve}</td>
                <td>{report.Cash}</td><td>{report.Equity - report.Cash}</td><td>{fees}</td>
                <td>{report.Equity}</td><td>{report.Equity - s.Cash}</td></tr>
                """));
        }

        html.Append("</table></article>");
        Quotes(html, experiment.History);
        for (int i = 0; i < reports.Count; i++)
        {
            Details(html, i, experiment.Cases[i], reports[i]);
        }

        return html.Append("</main></body></html>").ToString();
    }

    private static void Quotes(StringBuilder html, Observation[] rows)
    {
        html.Append("""
            <section><details open><summary>Quote history and simulation rules</summary>
            <p>Rank chooses the higher percentage change in the ask from the first row to the second. X wins ties.
            Slice buys X. Timer buys Y. A zero share count disables a strategy.</p>
            <p>Limits use the second ask. Starting on the third row, buys share the available size in the order shown below.
            Each filled order costs 1 USD. Unfilled entries expire at the end or on exit.</p>
            <p>Timer sells all its shares at the first bid at or after its deadline, before another entry fill.
            Sales assume sufficient liquidity. Settlement is immediate.</p>
            <article><table><tr><th>Minute</th><th>X bid</th><th>X ask</th><th>X size</th><th>Y bid</th><th>Y ask</th><th>Y size</th></tr>
            """);
        foreach (Observation row in rows)
        {
            html.Append(Invariant($"""
                <tr><td>{row.Minute}</td><td>{row.X.Bid}</td><td>{row.X.Ask}</td><td>{row.X.Size}</td>
                <td>{row.Y.Bid}</td><td>{row.Y.Ask}</td><td>{row.Y.Size}</td></tr>
                """));
        }

        html.Append("</table></article></details></section>");
    }

    private static void Details(StringBuilder html, int index, Settings s, Report report)
    {
        html.Append(Invariant($"""
            <section id="run{index}"><small>Run {index + 1}</small><h2>Net gain {report.Equity - s.Cash} USD</h2>
            Rank {s.Rank} &middot; Slice {s.Slice} &middot; Timer {s.Timer} &middot; Hold {s.HoldMinutes} min from first fill
            <h3>Requests in priority order</h3>
            <article><table><tr><th>Strategy</th><th>Symbol</th><th>Shares</th><th>Limit</th><th>Required</th><th>Available</th><th>Decision</th></tr>
            """));
        foreach (Decision decision in report.Decisions)
        {
            Request r = decision.Request;
            string outcome = decision.Approved ? "<b>Approved</b>" : "<strong>Insufficient cash</strong>";
            html.Append(Invariant($"""
                <tr><td>{r.Owner}</td><td>{r.Symbol}</td><td>{r.Shares}</td><td>{r.Limit}</td>
                <td>{r.Required}</td><td>{decision.Available}</td><td>{outcome}</td></tr>
                """));
        }

        html.Append("""
            </table></article><h3>Fills &middot; negative shares indicate a sale</h3>
            <article><table><tr><th>Minute</th><th>Strategy</th><th>Symbol</th><th>Shares</th><th>Price</th><th>Fee</th></tr>
            """);
        foreach (Trade t in report.Trades)
        {
            html.Append(Invariant($"<tr><td>{t.Minute}</td><td>{t.Owner}</td><td>{t.Symbol}</td><td>{t.Shares}</td><td>{t.Price}</td><td>{t.Fee}</td></tr>"));
        }

        html.Append("""
            </table></article><h3>Approved strategies &middot; costs and proceeds include fees</h3>
            <article><table><tr><th>Strategy</th><th>Symbol</th><th>Held</th><th>Unfilled</th><th>Cost</th><th>Proceeds</th><th>Mark</th><th>Gain</th></tr>
            """);
        foreach (Result p in report.Positions)
        {
            html.Append(Invariant($"""
                <tr><td>{p.Owner}</td><td>{p.Symbol}</td><td>{p.Shares}</td><td>{p.Expired}</td>
                <td>{p.Cost}</td><td>{p.Proceeds}</td><td>{p.Mark}</td><td>{p.Gain}</td></tr>
                """));
        }

        html.Append("</table></article>");
        Timeline(html, report.Trace);
        html.Append("<p><a href=\"#top\">Back to comparison</a></p></section>");
    }

    private static void Timeline(StringBuilder html, List<Step> trace)
    {
        html.Append("""
            <details><summary>Follow orders and cash through the replay</summary>
            <p>Each row shows balances after the action. Size left is the remaining offer for
            that symbol on that quote. Available cash excludes the protected reserve and commitments.</p>
            <article><table><tr><th>Minute</th><th>Owner</th><th>Action</th><th>Size left</th><th>Cash</th><th>Committed</th><th>Available</th></tr>
            """);
        foreach (Step step in trace)
        {
            html.Append(Invariant($"""
                <tr><td>{step.Minute}</td><td>{step.Owner}</td><td>{step.Action}</td><td>{step.SizeLeft}</td>
                <td>{step.Cash}</td><td>{step.Committed}</td><td>{step.Available}</td></tr>
                """));
        }

        html.Append("</table></article></details>");
    }
}
