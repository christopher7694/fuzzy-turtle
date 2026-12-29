namespace FuzzyTurtle;

internal static class Program
{
    private const string MockAddress = "http://127.0.0.1:5088";

    internal static Task<int> Main(string[] args)
    {
        return RunAsync(args, Console.Out, Console.Error,
            () => MockSchwab.Create(MockAddress), () => RunStrategyAsync(new Uri(MockAddress)));
    }

    internal static async Task<int> RunAsync(string[] args, TextWriter output, TextWriter errors,
        Func<WebApplication> createMock, Func<Task<string>> runStrategy)
    {
        if (args is ["mock"])
        {
            await using WebApplication app = createMock();
            await app.RunAsync();
            return 0;
        }

        if (args is ["run"])
        {
            try
            {
                string result = await runStrategy();
                output.WriteLine(result);
                return 0;
            }
            catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException
                or System.Text.Json.JsonException)
            {
                errors.WriteLine(ex.Message);
                return 1;
            }
        }

        errors.WriteLine("Use 'mock' to start the local service or 'run' to run the strategy once.");
        return 2;
    }

    internal static async Task<string> RunStrategyAsync(Uri origin)
    {
        using HttpClientHandler handler = CreateMockHandler();
        using HttpClient http = new(handler);
        SchwabClient client = new(http, origin);
        return await StrategyRunner.RunOnceAsync(client);
    }

    internal static HttpClientHandler CreateMockHandler()
    {
        return new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false
        };
    }
}
