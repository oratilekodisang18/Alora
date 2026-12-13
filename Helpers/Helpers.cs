using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;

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
    public static DateOnly OnYear(DateOnly birthday, int year)
    {
        var day = Math.Min(birthday.Day, DateTime.DaysInMonth(year, birthday.Month));
        return new DateOnly(year, birthday.Month, day);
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
        ("Mine", "Book");
}
