using System.Globalization;

namespace LazyTuiHub.Plugin.Examples.DailyJournal;

internal static class DailyJournalDates
{
    private const string DateFormat = "yyyy-MM-dd";

    public static string TodayUtc() =>
        DateOnly.FromDateTime(DateTime.UtcNow).ToString(DateFormat, CultureInfo.InvariantCulture);

    public static DateOnly ParseExact(string dateKey) =>
        DateOnly.TryParseExact(dateKey, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed
            : throw new ArgumentException($"Expected a date formatted as {DateFormat}.", nameof(dateKey));

    public static string ParseOrToday(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return TodayUtc();
        return ParseExact(value.Trim()).ToString(DateFormat, CultureInfo.InvariantCulture);
    }
}
