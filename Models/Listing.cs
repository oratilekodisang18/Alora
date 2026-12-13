using System.ComponentModel.DataAnnotations;

namespace Alora.Models;

public class Listing
{
    public int Id { get; set; }

    // Ownership: every query for listings filters on this.
    public string AgentId { get; set; } = "";
    public ApplicationUser Agent { get; set; } = null!;

    [Required, StringLength(80)] public string Title { get; set; } = "";
    [Required, StringLength(60)] public string Suburb { get; set; } = "";
    public int Price { get; set; }
    public int Bedrooms { get; set; }

    public bool IsTenanted { get; set; }
    public string? OccupantId { get; set; }
    public ApplicationUser? Occupant { get; set; }

    // Minimum hours between a booking and the viewing, for occupied homes.
    public int NoticeHours { get; set; } = 48;

    [StringLength(400)] public string? Notes { get; set; }

    // The buyer link is /v/{PublicCode}. A random code, so buyers can't guess other listings by counting ids.
    public string PublicCode { get; set; } = Guid.NewGuid().ToString("N")[..10];

    public DateTime CreatedAt { get; set; }

    public List<ViewingWindow> Windows { get; set; } = new();
    public List<Viewing> Viewings { get; set; } = new();
}
