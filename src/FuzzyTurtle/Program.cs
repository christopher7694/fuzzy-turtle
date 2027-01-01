using System.Globalization;

namespace FuzzyTurtle;

internal static class Program
{
    internal static int Main(string[] args)
    {
        return Run(args, Console.Out, Console.Error, Console.In);
    }

    internal static int Run(string[] args, TextWriter output, TextWriter error, TextReader input)
    {
        DateOnly? firstDate = null;
        if (args is ["--replay-spy" or "--compare-spy", var date] &&
            DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly parsed))
        {
            firstDate = parsed;
        }

        if (args is ["--replay-spy" or "--compare-spy"] || firstDate.HasValue)
        {
            try
            {
                SpyReplay.Run(input, output, firstDate, args[0] == "--compare-spy");
                return 0;
            }
            catch (Exception exception) when (exception is FormatException or ArgumentException or OverflowException)
            {
                error.WriteLine("Invalid SPY replay data.");
                return 2;
            }
        }

        if (args is [] or ["--dry-run"])
        {
            output.WriteLine("Dry run. No orders will be sent.");
            return 0;
        }

        error.WriteLine("Only dry runs are supported. Usage: FuzzyTurtle [--dry-run | --replay-spy [yyyy-MM-dd] | --compare-spy [yyyy-MM-dd]]");
        return 2;
    }
}
