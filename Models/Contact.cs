using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Alora.Helpers;

namespace Alora.Models;

// One Contact shape for both modules: buyers who book become contacts,
// and the CSV upload (Module B) creates contacts with birthdays.
public class Contact
{
    public int Id { get; set; }

    public string AgentId { get; set; } = "";
    public ApplicationUser Agent { get; set; } = null!;

    [Required, StringLength(80)] public string Name { get; set; } = "";
    [Required, EmailAddress, StringLength(120)] public string Email { get; set; } = "";

    // The birthday is stored as three optional numbers. Many agents only know the day and month,
    // so the year is optional. Month and day are plain columns, which also makes
    // "who has a birthday in March?" a simple database query.
    public int? BirthMonth { get; set; }
    public int? BirthDayOfMonth { get; set; }
    public int? BirthYear { get; set; }

    [StringLength(200)] public string? Notes { get; set; }

    public ContactSource Source { get; set; }
    public DateTime CreatedAt { get; set; }

    [NotMapped] public bool HasBirthday => BirthMonth.HasValue && BirthDayOfMonth.HasValue;

    // The date this birthday falls on in a given year (29 Feb becomes 28 Feb in non-leap years).
    public DateOnly? BirthdayIn(int year) =>
        HasBirthday ? Birthdays.OnYear(BirthMonth!.Value, BirthDayOfMonth!.Value, year) : null;

    // The age they turn in that year, only if we know their birth year.
    public int? AgeIn(int year) => BirthYear is int y ? year - y : null;
}
