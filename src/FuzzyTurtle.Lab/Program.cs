using System.Text.Json;

namespace FuzzyTurtle.Lab;

internal sealed record Experiment(Settings[] Cases, Observation[] History);

internal static class Program
{
    internal static int Main(string[] args)
    {
        return Run(args, Console.Error);
    }

    internal static int Run(string[] args, TextWriter errors)
    {
        bool rules = args.Length == 3 && args[0] == "--rules";
        bool evaluate = args.Length == 3 && args[0] == "--evaluate";
        if (args.Length != 2 && !rules && !evaluate)
        {
            errors.WriteLine("Supply an experiment JSON path and a new HTML path.");
            return 2;
        }

        try
        {
            string report = evaluate ? RenderEvaluation(File.ReadAllText(args[1]))
                : rules ? RenderRules(File.ReadAllText(args[1])) : Render(File.ReadAllText(args[0]));
            using FileStream file = new(args[^1], FileMode.CreateNew);
            using StreamWriter writer = new(file);
            writer.Write(report);
            return 0;
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or ArithmeticException
            or IOException or UnauthorizedAccessException)
        {
            errors.WriteLine(ex.Message);
            return 1;
        }
    }

    internal static string RenderRules(string json)
    {
        RuleExperiment? experiment = JsonSerializer.Deserialize<RuleExperiment>(json, JsonSerializerOptions.Strict);
        ArgumentNullException.ThrowIfNull(experiment);
        return RuleReplay.Render(experiment);
    }

    internal static string RenderEvaluation(string json)
    {
        EvaluationSettings? settings = JsonSerializer.Deserialize<EvaluationSettings>(json, JsonSerializerOptions.Strict);
        ArgumentNullException.ThrowIfNull(settings);
        return StrategyEvaluation.Render(settings);
    }

    internal static string Render(string json)
    {
        Experiment? experiment = JsonSerializer.Deserialize<Experiment>(json, JsonSerializerOptions.Strict);
        ArgumentNullException.ThrowIfNull(experiment);
        ArgumentOutOfRangeException.ThrowIfZero(experiment.Cases.Length);
        foreach (Observation row in experiment.History)
        {
            ArgumentNullException.ThrowIfNull(row);
        }

        List<Report> reports = [];
        foreach (Settings settings in experiment.Cases)
        {
            ArgumentNullException.ThrowIfNull(settings);
            reports.Add(Replay.Run(settings, experiment.History));
        }

        return Page.Build(experiment, reports);
    }
}
