using System.Globalization;

namespace FuzzyTurtle;

internal static class SpyCsv
{
    internal static Bar Parse(string line)
    {
        if (line.Split(',') is not [string time, string open, string high, string low, string close, string volume])
        {
            throw new FormatException("Expected six CSV fields.");
        }

        CultureInfo culture = CultureInfo.InvariantCulture;
        DateTimeOffset start = DateTimeOffset.ParseExact(time, "yyyy-MM-dd HH:mm:ss", culture, DateTimeStyles.AssumeUniversal);
        return new Bar("SPY", start, start.AddMinutes(5),
            decimal.Parse(open, culture), decimal.Parse(high, culture), decimal.Parse(low, culture),
            decimal.Parse(close, culture), long.Parse(volume, culture));
    }
}
