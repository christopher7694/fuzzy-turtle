namespace FuzzyTurtle;

internal static class Program
{
    internal static int Main(string[] args)
    {
        return Run(args, Console.Out, Console.Error, Console.In);
    }

    internal static int Run(string[] args, TextWriter output, TextWriter error, TextReader input)
    {
        if (args is ["--replay-spy"])
        {
            try
            {
                SpyReplay.Run(input, output);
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

        error.WriteLine("Only dry runs are supported. Usage: FuzzyTurtle [--dry-run | --replay-spy]");
        return 2;
    }
}
