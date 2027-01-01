using System.Net.Sockets;

namespace FuzzyTurtle.Paper;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args is not ([] or ["--once"] or ["--execute-paper"] or ["--stop"] or ["--watch"] or ["--status"] or ["--history"]))
        {
            Console.Error.WriteLine("Use --once, --execute-paper, --stop, --watch, --status, --history or no arguments for continuous observation.");
            return 2;
        }

        string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FuzzyTurtle", "paper");
        Directory.CreateDirectory(directory);
        string halt = Path.Combine(directory, "stop");
        if (args is ["--stop"])
        {
            File.WriteAllText(halt, "Stop requested.");
            return 0;
        }

        string path = Path.Combine(directory, "cycle.jsonl");
        if (args is ["--watch"] or ["--status"] or ["--history"])
        {
            return Journal.View(path, args[0] == "--watch", args[0] == "--history");
        }

        using Journal journal = new(path);
        using CancellationTokenSource stop = new();
        File.Delete(halt);
        using Timer watcher = new(_ =>
        {
            if (File.Exists(halt))
            {
                stop.Cancel();
            }
        }, null, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stop.Cancel();
        };
        bool execute = args is ["--execute-paper"];
        journal.Record(execute ? "Paper execution enabled." : "Observation only.", journal.State);
        return Run(journal, args is ["--once"], () => new PaperGateway(journal.State).Poll(journal, execute, stop.Token),
            TimeSpan.FromMinutes(1), stop.Token);
    }

    internal static int Run(Journal journal, bool once, Action poll, TimeSpan interval, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                poll();
                if (once)
                {
                    return 0;
                }
            }
            catch (Exception error) when (stop.IsCancellationRequested && error is OperationCanceledException
                or ObjectDisposedException or IOException or SocketException)
            {
                break;
            }
            catch (Exception error) when (error is SocketException or IOException or ObjectDisposedException
                or InvalidDataException or FormatException or InvalidOperationException)
            {
                string reason = error switch
                {
                    SocketException socket => socket.SocketErrorCode.ToString(),
                    InvalidDataException => error.Message,
                    IOException when error.GetType() == typeof(IOException) => error.Message,
                    _ => error.GetType().Name
                };
                journal.Record($"Gateway check failed. {reason}", journal.State);
                if (once)
                {
                    return 1;
                }
            }

            if (stop.WaitHandle.WaitOne(interval))
            {
                break;
            }
        }

        journal.Record("Stopped.", journal.State);
        return 0;
    }
}
