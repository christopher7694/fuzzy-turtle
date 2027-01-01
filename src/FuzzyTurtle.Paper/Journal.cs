using System.Text.Json;

namespace FuzzyTurtle.Paper;

internal sealed class JournalException(IOException cause) : Exception("Journal write failed. Runner stopped.", cause);

internal sealed class Journal : IDisposable
{
    private sealed record Entry(DateTimeOffset Time, string Reason, Ledger? State, Snapshot? View);

    private readonly FileStream stream;
    private readonly FileStream lease;
    internal Ledger? State
    {
        get; private set;
    }

    internal Journal(string path)
    {
        lease = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        try
        {
            stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
            using StreamReader reader = new(stream, leaveOpen: true);
            string? last = null;
            while (reader.ReadLine() is { } line)
            {
                last = line;
            }

            if (last != null)
            {
                State = (JsonSerializer.Deserialize<Entry>(last) ?? throw new InvalidDataException()).State;
                stream.Seek(-1, SeekOrigin.End);
                if (stream.ReadByte() != '\n')
                {
                    throw new InvalidDataException("Incomplete journal. Review before restarting.");
                }
            }
        }
        catch
        {
            stream?.Dispose();
            lease.Dispose();
            throw;
        }
    }

    internal void Record(string reason, Ledger? state, Snapshot? view = null)
    {
        Entry entry = new(DateTimeOffset.UtcNow, reason, state, view);
        try
        {
            stream.Write(JsonSerializer.SerializeToUtf8Bytes(entry));
            stream.WriteByte((byte)'\n');
            stream.Flush(true);
        }
        catch (IOException error)
        {
            throw new JournalException(error);
        }

        State = state;
        Console.WriteLine(Describe(entry));
    }

    internal static int View(string path, bool follow, bool history)
    {
        if (!File.Exists(path))
        {
            Console.WriteLine("No paper journal yet.");
            return 1;
        }

        using FileStream file = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using StreamReader reader = new(file);
        Queue<string> recent = new();
        bool initial = true;
        bool stale = false;
        DateTimeOffset? latest = null;
        System.Text.StringBuilder partial = new();
        do
        {
            while (reader.Read() is int c and >= 0)
            {
                if (c != '\n')
                {
                    partial.Append((char)c);
                    continue;
                }

                Entry entry = JsonSerializer.Deserialize<Entry>(partial.ToString()) ?? throw new InvalidDataException();
                partial.Clear();
                latest = entry.Time;
                stale = false;
                if (history)
                {
                    Console.WriteLine(Describe(entry));
                    continue;
                }

                if (initial && recent.Count >= 10)
                {
                    recent.Dequeue();
                }

                recent.Enqueue(Describe(entry));
            }

            while (recent.TryDequeue(out string? message))
            {
                Console.WriteLine(message);
            }

            if (!history && !stale && DateTimeOffset.UtcNow - latest > TimeSpan.FromMinutes(2))
            {
                Console.WriteLine("No update for over two minutes. Check whether the runner is still running.");
                stale = true;
            }

            initial = false;
            if (follow)
            {
                Thread.Sleep(1000);
            }
        }
        while (follow);

        return 0;
    }

    private static string Describe(Entry entry)
    {
        string text = FormattableString.Invariant($"{entry.Time:yyyy-MM-dd HH:mm:ss} UTC  {entry.Reason}");
        if (entry.View is { } v)
        {
            DateTime local = TimeZoneInfo.ConvertTime(v.Now, TimeZoneInfo.FindSystemTimeZoneById("America/New_York")).DateTime;
            string date = local.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);
            string? hours = v.Hours.Split(';').FirstOrDefault(h => h.StartsWith(date, StringComparison.Ordinal));
            text += FormattableString.Invariant($"  Gateway OK | {local:HH:mm} ET {hours} | SPY {v.Position} | open order {v.Open} | USD equity {v.Equity:F2}");
            if (v.Filled > 0)
            {
                text += FormattableString.Invariant($" | filled {v.Filled} at {v.Fill}");
            }
        }

        if (entry.State is { } s)
        {
            text += FormattableString.Invariant($" | gross {s.Gross:F2} | max realized drawdown {s.Drawdown:F2}");
            if (s.Pending is { } pending)
            {
                text += FormattableString.Invariant($" | pending #{pending.Id} since {pending.Sent:O}");
            }
        }

        return text;
    }

    public void Dispose()
    {
        stream.Dispose();
        lease.Dispose();
    }
}
