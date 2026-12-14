using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Alora.Data;
using Alora.Helpers;

namespace Alora.Controllers;

// The agent's list of every viewing from today onwards, including cancelled ones,
// so a buyer cancelling or rescheduling is visible to the agent.
public class ViewingsController : AgentController
{
    public ViewingsController(ApplicationDbContext db) : base(db) { }

    public async Task<IActionResult> Index()
    {
        var from = SaClock.Now.Date;
        var viewings = await Db.Viewings.AsNoTracking()
            .Where(v => v.Listing.AgentId == AgentId && v.StartsAt >= from)
            .Include(v => v.Listing).Include(v => v.Contact).Include(v => v.Notice)
            .OrderBy(v => v.StartsAt)
            .ToListAsync();
        return View(viewings);
    }
}
