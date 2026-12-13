using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace Alora.Models;

// Identity gives us Id, Email, PasswordHash (hashed, never plain text), lockout, etc.
// We only add a display name.
public class ApplicationUser : IdentityUser
{
    [StringLength(80)]
    public string DisplayName { get; set; } = "";
}
