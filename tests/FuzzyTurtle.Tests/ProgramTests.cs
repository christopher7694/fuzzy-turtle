using Microsoft.AspNetCore.Builder;
using Xunit;

namespace FuzzyTurtle.Tests;

public sealed class ProgramTests
{
    [Fact]
    public async Task EntryPointRejectsUnknownCommands()
    {
        Assert.Equal(2, await Program.Main([]));
    }

    [Fact]
    public void MockTransportDisablesRedirectsAndProxies()
    {
        using HttpClientHandler handler = Program.CreateMockHandler();
        Assert.False(handler.AllowAutoRedirect);
        Assert.False(handler.UseProxy);
    }

    [Fact]
    public async Task RunsStrategyAndReportsErrors()
    {
        using StringWriter output = new();
        using StringWriter errors = new();
        int success = await Program.RunAsync(["run"], output, errors,
            () => throw new InvalidOperationException(), () => Task.FromResult("decision"));
        Assert.Equal(0, success);
        Assert.Contains("decision", output.ToString(), StringComparison.Ordinal);
        Assert.Empty(errors.ToString());

        int failure = await Program.RunAsync(["run"], output, errors,
            () => throw new InvalidOperationException(), () => throw new HttpRequestException("offline"));
        Assert.Equal(1, failure);
        Assert.Contains("offline", errors.ToString(), StringComparison.Ordinal);

        errors.GetStringBuilder().Clear();
        int invalid = await Program.RunAsync([], output, errors,
            () => throw new InvalidOperationException(), () => throw new InvalidOperationException());
        Assert.Equal(2, invalid);
        Assert.Contains("Use 'mock'", errors.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task StartsAndStopsMockCommand()
    {
        using StringWriter output = new();
        using StringWriter errors = new();
        bool started = false;
        WebApplication CreateMock()
        {
            WebApplication app = MockSchwab.Create("http://127.0.0.1:0");
            app.Lifetime.ApplicationStarted.Register(() =>
            {
                started = true;
                app.Lifetime.StopApplication();
            });
            return app;
        }

        int result = await Program.RunAsync(["mock"], output, errors, CreateMock,
            () => throw new InvalidOperationException());
        Assert.Equal(0, result);
        Assert.True(started);
        Assert.Empty(errors.ToString());
    }
}
