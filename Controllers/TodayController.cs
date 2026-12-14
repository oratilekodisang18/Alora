using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Alora.Data;
using Alora.Helpers;
using Alora.Models;
using Alora.ViewModels;

namespace Alora.Controllers;

public class TodayController : AgentController
{
    private readonly UserManager<ApplicationUser> _users;

    public TodayController(ApplicationDbContext db, UserManager<ApplicationUser> users) : base(db) => _users = users;

    public async Task<IActionResult> Index()
    {
        var now = SaClock.Now;
        var today = now.Date;
        var tomorrow = today.AddDays(1);

        // 1. Today's viewings. Note the AgentId filter: an agent can only ever see their own listings' viewings.
        var viewings = await Db.Viewings.AsNoTracking()
            .Where(v => v.Listing.AgentId == AgentId && v.StartsAt >= today && v.StartsAt < tomorrow && v.Status != ViewingStatus.Cancelled)
            .Include(v => v.Listing).Include(v => v.Contact).Include(v => v.Notice)
            .OrderBy(v => v.StartsAt)
            .ToListAsync();

        // Group by property so the agent (and the tenant) see one visit per home, not scattered trips.
        var groups = viewings
            .GroupBy(v => v.ListingId)
            .Select(g => new ViewingGroup(g.First().Listing, g.ToList()))
            .ToList();

        // 2. Needs attention: upcoming viewings where the occupant hasn't confirmed, or said no.
        var attention = await Db.Viewings.AsNoTracking()
            .Where(v => v.Listing.AgentId == AgentId && v.Status == ViewingStatus.Booked && v.StartsAt >= now
                        && v.Notice != null && v.Notice.Response != NoticeResponse.Confirmed)
            .Include(v => v.Listing).Include(v => v.Notice)
            .OrderBy(v => v.StartsAt).Take(10)
            .ToListAsync();

        // 3. Birthdays. An agent has hundreds of contacts, not millions, so we load this agent's
        //    contacts and work out the dates in C#. It also lets us handle 29 Feb properly.
        var todayDate = DateOnly.FromDateTime(today);
        var thisMonth = todayDate.Month;
        var contacts = await Db.Contacts.AsNoTracking()
            .Where(c => c.AgentId == AgentId && c.BirthMonth == thisMonth && c.BirthDayOfMonth != null)
            .ToListAsync();

        var items = contacts
            .Select(c => new BirthdayItem(c, c.BirthdayIn(todayDate.Year)!.Value, c.AgeIn(todayDate.Year)))
            .ToList();

        var me = await _users.GetUserAsync(User);

        return View(new TodayViewModel
        {
            Now = now,
            Greeting = now.Hour < 12 ? "Good morning" : now.Hour < 17 ? "Good afternoon" : "Good evening",
            AgentName = me?.DisplayName ?? "",
            Groups = groups,
            NeedsAttention = attention,
            BirthdaysToday = items.Where(i => i.Date == todayDate).OrderBy(i => i.Contact.Name).ToList(),
            UpcomingThisMonth = items.Where(i => i.Date > todayDate && i.Date.Month == todayDate.Month).OrderBy(i => i.Date).ToList()
        });
    }
}
