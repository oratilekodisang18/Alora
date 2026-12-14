using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Alora.Data;
using Alora.Helpers;
using Alora.Models;
using Alora.ViewModels;

namespace Alora.Controllers;

[Authorize(Roles = Roles.Buyer)]
public class BookController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;

    public BookController(ApplicationDbContext db, UserManager<ApplicationUser> users)
    {
        _db = db;
        _users = users;
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // The link an agent shares: /v/{code}
    [HttpGet("/v/{code}")]
    public async Task<IActionResult> Index(string code, int? reschedule)
    {
        var vm = await BuildAsync(code, new BookForm { RescheduleOfId = reschedule });
        return vm is null ? NotFound() : View(vm);
    }

    [HttpPost("/v/{code}")]
    public async Task<IActionResult> Index(string code, BookForm form)
    {
        var listing = await _db.Listings.Include(l => l.Windows).FirstOrDefaultAsync(l => l.PublicCode == code);
        if (listing is null) return NotFound();

        if (!ModelState.IsValid) return View(await BuildAsync(code, form));

        // Never trust the posted time. Recompute the real slots and check the choice is one of them.
        var slots = await AvailableSlotsAsync(listing);
        var startsAt = form.StartsAt!.Value;
        if (!slots.Contains(startsAt))
        {
            ModelState.AddModelError("", "That time isn't available any more. Pick another.");
            return View(await BuildAsync(code, form));
        }

        var now = SaClock.Now;
        var mine = await _db.Viewings
            .Where(v => v.ListingId == listing.Id && v.BuyerId == UserId && v.Status == ViewingStatus.Booked && v.StartsAt >= now)
            .ToListAsync();

        if (form.RescheduleOfId is int oldId)
        {
            var old = mine.FirstOrDefault(v => v.Id == oldId);
            if (old is null) return NotFound();
            old.Status = ViewingStatus.Cancelled;   // reschedule = cancel the old one, book the new one, in one save
        }
        else if (mine.Count > 0)
        {
            ModelState.AddModelError("", "You already have a viewing here. Use Reschedule on My viewings instead.");
            return View(await BuildAsync(code, form));
        }

        // The buyer becomes a Contact for THIS agent (or we reuse the one that exists).
        var user = (await _users.GetUserAsync(User))!;
        var email = user.Email!.Trim().ToLowerInvariant();
        var contact = await _db.Contacts.FirstOrDefaultAsync(c => c.AgentId == listing.AgentId && c.Email == email);
        if (contact is null)
        {
            contact = new Contact { AgentId = listing.AgentId, Name = user.DisplayName, Email = email, Source = ContactSource.Buyer, CreatedAt = now };
            _db.Contacts.Add(contact);
        }

        var viewing = new Viewing
        {
            Listing = listing, Contact = contact, BuyerId = UserId,
            StartsAt = startsAt, Finance = form.Finance, Timeline = form.Timeline, CreatedAt = now
        };

        // Occupied home: booking automatically creates the notice for the tenant.
        if (listing.IsTenanted && listing.OccupantId is not null)
            viewing.Notice = new OccupantNotice { OccupantId = listing.OccupantId, SentAt = now };

        _db.Viewings.Add(viewing);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // The unique index caught two people booking the same slot at the same moment.
            ModelState.AddModelError("", "Someone just took that slot. Pick another.");
            return View(await BuildAsync(code, form));
        }

        return RedirectToAction(nameof(Confirmed), new { id = viewing.Id });
    }

    // Every home that has been opened for viewings, with its next free time.
    public async Task<IActionResult> Homes()
    {
        var listings = await _db.Listings.AsNoTracking()
            .Include(l => l.Windows)
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync();

        var cards = new List<HomeCard>();
        foreach (var l in listings)
        {
            var slots = await AvailableSlotsAsync(l);
            cards.Add(new HomeCard(l, slots.Count, slots.Count > 0 ? slots[0] : null, EarliestBookable(l)));
        }

        // Homes with open times first.
        return View(cards.OrderByDescending(c => c.OpenSlots > 0).ToList());
    }

    public async Task<IActionResult> Confirmed(int id)
    {
        var viewing = await _db.Viewings.AsNoTracking()
            .Include(v => v.Listing)
            .FirstOrDefaultAsync(v => v.Id == id && v.BuyerId == UserId);   // ownership check
        return viewing is null ? NotFound() : View(viewing);
    }

    public async Task<IActionResult> Mine()
    {
        var viewings = await _db.Viewings.AsNoTracking()
            .Where(v => v.BuyerId == UserId)
            .Include(v => v.Listing)
            .OrderByDescending(v => v.StartsAt)
            .ToListAsync();
        return View(viewings);
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(int id)
    {
        var viewing = await _db.Viewings.FirstOrDefaultAsync(v => v.Id == id && v.BuyerId == UserId);
        if (viewing is null) return NotFound();

        if (viewing.Status == ViewingStatus.Booked && viewing.StartsAt > SaClock.Now)
        {
            viewing.Status = ViewingStatus.Cancelled;
            await _db.SaveChangesAsync();
            TempData["Success"] = "Viewing cancelled.";
        }
        return RedirectToAction(nameof(Mine));
    }

    // ---- helpers ----

    private async Task<BookViewModel?> BuildAsync(string code, BookForm form)
    {
        var listing = await _db.Listings.AsNoTracking().Include(l => l.Windows).FirstOrDefaultAsync(l => l.PublicCode == code);
        if (listing is null) return null;

        var slots = await AvailableSlotsAsync(listing);
        var days = slots
            .GroupBy(s => DateOnly.FromDateTime(s))
            .OrderBy(g => g.Key)
            .Select(g => new SlotDay(g.Key, g.OrderBy(s => s).ToList()))
            .ToList();

        return new BookViewModel { Listing = listing, Days = days, Form = form, Earliest = EarliestBookable(listing) };
    }

    // For occupied homes "too soon" means inside the notice period, which is how the tenant is protected.
    private static DateTime EarliestBookable(Listing listing) =>
        SaClock.Now.AddHours(listing.IsTenanted ? listing.NoticeHours : 2);

    // Turns windows into bookable slots, minus anything too soon or already taken.
    // For occupied homes "too soon" means inside the notice period, which is how the tenant is protected.
    private async Task<List<DateTime>> AvailableSlotsAsync(Listing listing)
    {
        var earliest = EarliestBookable(listing);

        var taken = (await _db.Viewings
            .Where(v => v.ListingId == listing.Id && v.Status == ViewingStatus.Booked && v.StartsAt >= earliest)
            .Select(v => v.StartsAt)
            .ToListAsync()).ToHashSet();

        var result = new List<DateTime>();
        foreach (var w in listing.Windows)
        {
            var step = TimeSpan.FromMinutes(w.SlotMinutes);
            for (var s = w.Start; s + step <= w.End; s += step)
                if (s >= earliest && !taken.Contains(s)) result.Add(s);
        }
        return result.Distinct().OrderBy(s => s).ToList();
    }
}
