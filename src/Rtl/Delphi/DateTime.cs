using System.Globalization;

namespace Aow.Rtl;

public static class DelphiDateTime
{
    private static readonly DateTime s_epoch = new(1_899, 12, 30);

    // SYSUTILS.PAS FileDateToDateTime and DateTimeToFileDate use DOS two-second resolution.
    public static double FileDateToDateTime(int fileDate) => EncodeDate((fileDate >>> 25) + 1_980, (fileDate >> 21) & 0xF, (fileDate >> 16) & 0b1_1111) + EncodeTime((fileDate >> 11) & 0b1_1111, (fileDate >> 5) & 0b11_1111, (fileDate & 0b1_1111) * 2, millisecond: 0);

    // The DOS date and time of a file time, as SYSUTILS.PAS FileAge and TSearchRec.Time give it.
    internal static int FileDate(DateTime time)
    {
        return time.Year is < 1_980 or > 2_099
            ? 0
            : unchecked(((time.Year - 1_980) << 25) | (time.Month << 21) | (time.Day << 16) | (time.Hour << 11) | (time.Minute << 5) | (time.Second >> 1));
    }

    // SYSUTILS.PAS EncodeDate and EncodeTime.
    public static double EncodeDate(int year, int month, int day)
    {
        try
        {
            return (new DateTime(year, month, day) - s_epoch).TotalDays;
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new FormatException("Invalid argument to date encode");
        }
    }

    public static double EncodeTime(int hour, int minute, int second, int millisecond)
    {
        return hour is < 0 or >= 24 || minute is < 0 or >= 60 || second is < 0 or >= 60 || millisecond is < 0 or >= 1_000
            ? throw new FormatException("Invalid argument to time encode")
            : ((hour * 3_600_000) + (minute * 60_000) + (second * 1_000) + millisecond) / 86_400_000.0;
    }

    // SYSUTILS.PAS DateTimeToTimeStamp rounds to milliseconds and uses the absolute fraction.
    private static (int Hour, int Minute, int Second, int Millisecond) DecodeTime(double value)
    {
        long ticks = (long)Math.Round(value * 86_400_000, mode: MidpointRounding.ToEven);
        int dayMilliseconds = (int)Math.Abs(ticks % 86_400_000);
        int hour = dayMilliseconds / 3_600_000;
        int minute = dayMilliseconds / 60_000 % 60;
        int second = dayMilliseconds / 1_000 % 60;
        int millisecond = dayMilliseconds % 1_000;
        return (hour, minute, second, millisecond);
    }

    private static (int Year, int Month, int Day) DecodeDate(double value)
    {
        long rounded = (long)Math.Round(value * 86_400_000, mode: MidpointRounding.ToEven);
        long days = rounded / 86_400_000;
        int day;
        int month;
        int year;
        if (days + (s_epoch - DateTime.MinValue).Days < 0)
        {
            year = month = day = 0;
            return (year, month, day);
        }
        DateTime date = s_epoch.AddDays(days);
        year = date.Year;
        month = date.Month;
        day = date.Day;
        return (year, month, day);
    }

    public static string DateTimeToString(double value)
    {
        (int year, int month, int day) = DecodeDate(value);
        (int hour, int minute, int second, int millisecond) = DecodeTime(value);
        return new DateTime(year, month, day, hour, minute, second, millisecond: millisecond).ToString("M/d/yyyy h:mm:ss tt", provider: CultureInfo.InvariantCulture);
    }
}
