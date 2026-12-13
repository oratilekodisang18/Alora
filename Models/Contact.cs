using System.ComponentModel.DataAnnotations;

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

    public DateOnly? Birthday { get; set; }
    [StringLength(200)] public string? Notes { get; set; }

    public ContactSource Source { get; set; }
    public DateTime CreatedAt { get; set; }
}
