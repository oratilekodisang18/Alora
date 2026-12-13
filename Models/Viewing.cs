using System.ComponentModel.DataAnnotations;

namespace Alora.Models;

// A block of time the agent offers, e.g. Sat 10:00 to 12:00 in 30 minute slots.
// Slots are worked out from the window in code, they are not stored.
public class ViewingWindow
{
    public int Id { get; set; }
    public int ListingId { get; set; }
    public Listing Listing { get; set; } = null!;
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
    public int SlotMinutes { get; set; } = 30;
}

public class Viewing
{
    public int Id { get; set; }

    public int ListingId { get; set; }
    public Listing Listing { get; set; } = null!;

    // Null when the agent adds a viewing by hand for someone without an account.
    public string? BuyerId { get; set; }
    public ApplicationUser? Buyer { get; set; }

    public int ContactId { get; set; }
    public Contact Contact { get; set; } = null!;

    public DateTime StartsAt { get; set; }
    public ViewingStatus Status { get; set; } = ViewingStatus.Booked;

    public FinanceStatus Finance { get; set; }
    public MoveTimeline Timeline { get; set; }

    public ViewingFeedback Feedback { get; set; } = ViewingFeedback.None;
    public DateTime CreatedAt { get; set; }

    public OccupantNotice? Notice { get; set; }
}

// The record that the tenant was told, and what they said.
public class OccupantNotice
{
    public int Id { get; set; }
    public int ViewingId { get; set; }
    public Viewing Viewing { get; set; } = null!;

    public string OccupantId { get; set; } = "";
    public ApplicationUser Occupant { get; set; } = null!;

    public DateTime SentAt { get; set; }
    public NoticeResponse Response { get; set; } = NoticeResponse.Pending;
    public DateTime? RespondedAt { get; set; }

    [StringLength(200)] public string? DeclineReason { get; set; }
}
