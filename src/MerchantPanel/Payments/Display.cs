using System.Globalization;
using System.Text.RegularExpressions;

namespace MerchantPanel.Payments;

/// <summary>How the staff reads the data, whatever the language and time zone of the server.</summary>
public static partial class Display
{
    private static readonly TimeZoneInfo MerchantTime =
        TimeZoneInfo.FindSystemTimeZoneById("America/Argentina/Buenos_Aires");

    public static string Amount(Payment payment) =>
        string.Create(CultureInfo.InvariantCulture, $"{payment.Currency} {payment.AmountMinor / 100m:N2}");

    /// <summary>The spaces inside the date do not break, so on a phone only the time goes to a second line.</summary>
    public static string Time(DateTimeOffset time) =>
        TimeZoneInfo.ConvertTime(time, MerchantTime)
            .ToString("d\u00A0MMM\u00A0yyyy, HH:mm", CultureInfo.InvariantCulture);

    /// <summary>NotCharged becomes "Not charged".</summary>
    public static string Label(Enum value) =>
        WordStart().Replace(value.ToString(), match => $" {match.Value.ToLowerInvariant()}");

    /// <summary>The instant when a day starts for the merchant.</summary>
    public static DateTime StartOfDayUtc(DateOnly day) =>
        TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), MerchantTime);

    [GeneratedRegex("(?<!^)[A-Z]")]
    private static partial Regex WordStart();
}
