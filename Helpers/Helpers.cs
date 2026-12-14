using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using Alora.Models;

namespace Alora.Helpers;

// South Africa has no daylight saving, so SA time is always UTC+2.
// A fixed offset works on any server (Windows or Linux) without time zone IDs.
public static class SaClock
{
    public static DateTime Now => DateTime.UtcNow.AddHours(2);
    public static DateOnly Today => DateOnly.FromDateTime(Now);
}

public static class Birthdays
{
    // A 29 Feb birthday is celebrated on 28 Feb in years that aren't leap years.
    public static DateOnly OnYear(int month, int day, int year)
    {
        var d = Math.Min(day, DateTime.DaysInMonth(year, month));
        return new DateOnly(year, month, d);
    }

    private static readonly string[] FullFormats =
        { "yyyy-M-d", "yyyy/M/d", "d/M/yyyy", "d-M-yyyy", "d.M.yyyy", "d MMM yyyy", "d MMMM yyyy" };
    private static readonly string[] DayMonthFormats = { "d/M", "d-M", "d.M", "d MMM", "d MMMM" };

    // Reads a birthday from spreadsheet text. Accepts a full date (1990-03-14, 14/03/1990, 14 March 1990)
    // or just a day and month (14/03, 14 March). South African order: day before month.
    public static bool TryParse(string? text, out int month, out int day, out int? year)
    {
        month = day = 0;
        year = null;
        var s = (text ?? "").Trim();
        if (s.Length == 0) return false;
        var ci = CultureInfo.InvariantCulture;

        if (DateTime.TryParseExact(s, FullFormats, ci, DateTimeStyles.None, out var full))
        {
            // A birth year in the future or before 1900 is almost certainly a typo.
            if (full.Year < 1900 || DateOnly.FromDateTime(full) > SaClock.Today) return false;
            month = full.Month; day = full.Day; year = full.Year;
            return true;
        }

        // No year: check the day and month against a leap year (2000), so 29 Feb is allowed.
        foreach (var f in DayMonthFormats)
        {
            if (DateTime.TryParseExact(s + " 2000", f + " yyyy", ci, DateTimeStyles.None, out var dm))
            {
                month = dm.Month; day = dm.Day;
                return true;
            }
        }
        return false;
    }
}

public static class Fmt
{
    public static string Long(this DateTime d) => d.ToString("dddd d MMMM", CultureInfo.InvariantCulture);
    public static string Short(this DateTime d) => d.ToString("ddd d MMM", CultureInfo.InvariantCulture);
    public static string Time(this DateTime d) => d.ToString("HH:mm", CultureInfo.InvariantCulture);
    public static string Short(this DateOnly d) => d.ToString("ddd d MMM", CultureInfo.InvariantCulture);
    public static string DayNum(this DateOnly d) => d.Day.ToString(CultureInfo.InvariantCulture);

    public static string Rand(this int amount) =>
        "R " + amount.ToString("N0", CultureInfo.InvariantCulture).Replace(",", " ");

    public static string BirthdayText(this Contact c)
    {
        if (!c.HasBirthday) return "No birthday";
        var text = new DateOnly(2000, c.BirthMonth!.Value, c.BirthDayOfMonth!.Value).ToString("d MMM", CultureInfo.InvariantCulture);
        return c.BirthYear is int y ? $"{text} {y}" : text;
    }

    public static string Counted(this int n, string one, string many) => $"{n} {(n == 1 ? one : many)}";

    // Reads the [Display(Name = "...")] on an enum value, so the UI says "Bond approved" not "BondApproved".
    public static string Label(this Enum value)
    {
        var member = value.GetType().GetMember(value.ToString()).FirstOrDefault();
        return member?.GetCustomAttribute<DisplayAttribute>()?.Name ?? value.ToString();
    }
}

public static class RoleRouting
{
    // Where each role lands after signing in.
    public static (string Action, string Controller) HomeFor(Func<string, bool> inRole) =>
        inRole(Models.Roles.Agent) ? ("Index", "Today") :
        inRole(Models.Roles.Occupant) ? ("Index", "Occupant") :
        ("Homes", "Book");
}
