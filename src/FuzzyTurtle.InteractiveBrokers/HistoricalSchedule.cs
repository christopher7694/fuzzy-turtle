using System.Globalization;
using IBApi;

namespace FuzzyTurtle.InteractiveBrokers;

/// <summary>The Gateway's schedule range, time zone and regular trading sessions.</summary>
public sealed record HistoricalSchedule(DateTimeOffset Start, DateTimeOffset End, string TimeZoneId,
    IReadOnlyList<TradingSession> Sessions);

/// <summary>A session with its broker-assigned trading date and offset-aware boundaries.</summary>
public sealed record TradingSession(DateOnly TradingDate, DateTimeOffset Start, DateTimeOffset End);

internal sealed record ScheduleResponse(string Start, string End, string Zone, HistoricalSession[] Sessions)
{
    // Some Linux installations omit backward-compatible time zone aliases.
    internal static string CanonicalZoneId(string id)
    {
        return id == "US/Eastern" ? "America/New_York" : id;
    }

    internal HistoricalSchedule ToSchedule()
    {
        TimeZoneInfo zone = TimeZoneInfo.FindSystemTimeZoneById(CanonicalZoneId(Zone));
        TradingSession[] sessions = Array.ConvertAll(Sessions, session =>
        {
            DateOnly date = DateOnly.ParseExact(session.RefDate, "yyyyMMdd", CultureInfo.InvariantCulture);
            DateTimeOffset start = Parse(session.StartDateTime, zone);
            DateTimeOffset end = Parse(session.EndDateTime, zone);
            return end <= start
                ? throw new InvalidDataException("Expected a positive trading session duration.")
                : new TradingSession(date, start, end);
        });
        return new HistoricalSchedule(Parse(Start, zone), Parse(End, zone), Zone, Array.AsReadOnly(sessions));
    }

    private static DateTimeOffset Parse(string value, TimeZoneInfo zone)
    {
        DateTime local = DateTime.ParseExact(value, "yyyyMMdd-HH:mm:ss", CultureInfo.InvariantCulture);
        return zone.IsInvalidTime(local) || zone.IsAmbiguousTime(local)
            ? throw new InvalidDataException("Schedule time has no unique UTC offset.")
            : new DateTimeOffset(local, zone.GetUtcOffset(local));
    }
}
