using System.Text.Json;
using System.Text.Json.Serialization;

namespace FuzzyTurtle.Lab;

internal sealed record Experiment(Settings[] Cases, Observation[] History);

internal static class Program
{
    private static readonly JsonSerializerOptions Options = new()
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false
    };

    internal static int Main(string[] args)
    {
        if (args.Length != 2)
        {
            Console.Error.WriteLine("Supply an experiment JSON path and a new HTML path.");
            return 2;
        }

        try
        {
            string report = Render(File.ReadAllText(args[0]));
            using FileStream file = new(args[1], FileMode.CreateNew);
            using StreamWriter writer = new(file);
            writer.Write(report);
            return 0;
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or ArithmeticException
            or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    internal static string Render(string json)
    {
        Experiment? experiment = JsonSerializer.Deserialize<Experiment>(json, Options);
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
