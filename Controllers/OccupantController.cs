using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Alora.Data;
using Alora.Helpers;
using Alora.Models;

namespace Alora.Controllers;

[Authorize(Roles = Roles.Occupant)]
public class OccupantController : Controller
{
    private readonly ApplicationDbContext _db;
    public OccupantController(ApplicationDbContext db) => _db = db;

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // Occupants see the home, date and time. They never see who the buyer is.
    public async Task<IActionResult> Index()
    {
        var now = SaClock.Now;
        var notices = await _db.OccupantNotices.AsNoTracking()
            .Where(n => n.OccupantId == UserId && n.Viewing.Status == ViewingStatus.Booked && n.Viewing.StartsAt >= now)
            .Include(n => n.Viewing).ThenInclude(v => v.Listing)
            .OrderBy(n => n.Viewing.StartsAt)
            .ToListAsync();
        return View(notices);
    }

    [HttpPost]
    public async Task<IActionResult> Respond(int id, bool accept, string? reason)
    {
        var notice = await _db.OccupantNotices
            .FirstOrDefaultAsync(n => n.Id == id && n.OccupantId == UserId);   // ownership check
        if (notice is null) return NotFound();

        notice.Response = accept ? NoticeResponse.Confirmed : NoticeResponse.Declined;
        notice.RespondedAt = SaClock.Now;
        notice.DeclineReason = accept || string.IsNullOrWhiteSpace(reason)
            ? null
            : reason.Trim()[..Math.Min(reason.Trim().Length, 200)];

        await _db.SaveChangesAsync();
        TempData["Success"] = accept ? "Thanks, that time is confirmed." : "Noted. The agent will arrange another time.";
        return RedirectToAction(nameof(Index));
    }
}
