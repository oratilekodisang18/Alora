using System.ComponentModel.DataAnnotations;

namespace Alora.Models;

public enum ViewingStatus { Booked = 0, Cancelled = 1, Completed = 2, NoShow = 3 }

public enum NoticeResponse
{
    [Display(Name = "Awaiting occupant")] Pending = 0,
    [Display(Name = "Occupant confirmed")] Confirmed = 1,
    [Display(Name = "Occupant can't do this time")] Declined = 2
}

public enum ViewingFeedback { None = 0, Interested = 1, NotInterested = 2, Offer = 3 }

public enum ContactSource { Manual = 0, Csv = 1, Buyer = 2 }

// The two qualifying questions a buyer answers when booking.
public enum FinanceStatus
{
    [Display(Name = "Paying cash")] Cash = 0,
    [Display(Name = "Bond approved")] BondApproved = 1,
    [Display(Name = "Bond application in progress")] BondInProgress = 2,
    [Display(Name = "Haven't applied yet")] NotYet = 3
}

public enum MoveTimeline
{
    [Display(Name = "Within a month")] WithinMonth = 0,
    [Display(Name = "In 1 to 3 months")] OneToThree = 1,
    [Display(Name = "More than 3 months")] ThreePlus = 2,
    [Display(Name = "Just looking")] JustLooking = 3
}
