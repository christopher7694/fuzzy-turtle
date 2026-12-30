namespace FuzzyTurtle;

internal static class Program
{
    internal static int Main(string[] args)
    {
        return Run(args, Console.Out, Console.Error);
    }

    internal static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args is [] or ["--dry-run"])
        {
            output.WriteLine("Dry run. No orders will be sent.");
            return 0;
        }

        error.WriteLine("Only dry runs are supported. Usage: FuzzyTurtle [--dry-run]");
        return 2;
    }
}
