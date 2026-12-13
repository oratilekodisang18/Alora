using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Alora.Models;

namespace Alora.ViewModels;

// ---- Today dashboard ----
public record ViewingGroup(Listing Listing, List<Viewing> Viewings);
public record BirthdayItem(Contact Contact, DateOnly Date, int Turning);

public class TodayViewModel
{
    public DateTime Now { get; set; }
    public string Greeting { get; set; } = "";
    public string AgentName { get; set; } = "";
    public List<ViewingGroup> Groups { get; set; } = new();
    public List<Viewing> NeedsAttention { get; set; } = new();
    public List<BirthdayItem> BirthdaysToday { get; set; } = new();
    public List<BirthdayItem> UpcomingThisMonth { get; set; } = new();
    public int ViewingCount => Groups.Sum(g => g.Viewings.Count);
}

// ---- Forms. We bind to these (not to the entities) so a user can't set fields we never put on the form. ----
public class ListingForm
{
    [Required, StringLength(80)] public string Title { get; set; } = "";
    [Required, StringLength(60)] public string Suburb { get; set; } = "";
    [Range(100_000, 100_000_000, ErrorMessage = "Enter a price between R 100 000 and R 100 000 000.")] public int Price { get; set; }
    [Range(0, 10)] public int Bedrooms { get; set; } = 2;
    public bool IsTenanted { get; set; }
    public string? OccupantId { get; set; }
    [Range(24, 168, ErrorMessage = "Notice must be between 24 and 168 hours.")] public int NoticeHours { get; set; } = 48;
    [StringLength(400)] public string? Notes { get; set; }
    public List<SelectListItem> Occupants { get; set; } = new();
}

public class WindowForm
{
    public int ListingId { get; set; }
    [Required] public DateOnly Date { get; set; }
    [Required] public TimeOnly Start { get; set; }
    [Required] public TimeOnly End { get; set; }
    [Range(15, 120)] public int SlotMinutes { get; set; } = 30;
}

// ---- Buyer booking ----
public record SlotDay(DateOnly Date, List<DateTime> Slots);

public class BookForm
{
    [Required(ErrorMessage = "Pick a time.")] public DateTime? StartsAt { get; set; }
    public FinanceStatus Finance { get; set; }
    public MoveTimeline Timeline { get; set; }
    public int? RescheduleOfId { get; set; }
}

public class BookViewModel
{
    public Listing Listing { get; set; } = null!;
    public List<SlotDay> Days { get; set; } = new();
    public BookForm Form { get; set; } = new();
}

// ---- Accounts ----
public class LoginForm
{
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password)] public string Password { get; set; } = "";
    public bool RememberMe { get; set; }
}

public class RegisterForm
{
    [Required, StringLength(80)] public string DisplayName { get; set; } = "";
    [Required, EmailAddress, StringLength(120)] public string Email { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 8), DataType(DataType.Password)] public string Password { get; set; } = "";
}
