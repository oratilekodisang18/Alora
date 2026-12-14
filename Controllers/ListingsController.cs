using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Alora.Data;
using Alora.Helpers;
using Alora.Models;
using Alora.ViewModels;

namespace Alora.Controllers;

public class ListingsController : AgentController
{
    private readonly UserManager<ApplicationUser> _users;

    public ListingsController(ApplicationDbContext db, UserManager<ApplicationUser> users) : base(db) => _users = users;

    public async Task<IActionResult> Index()
    {
        var listings = await Db.Listings.AsNoTracking()
            .Where(l => l.AgentId == AgentId)
            .Include(l => l.Windows)
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync();
        return View(listings);
    }

    [HttpGet]
    public async Task<IActionResult> Create() => View(new ListingForm { Occupants = await OccupantOptions() });

    [HttpPost]
    public async Task<IActionResult> Create(ListingForm form)
    {
        if (form.IsTenanted)
        {
            var occupant = string.IsNullOrEmpty(form.OccupantId) ? null : await _users.FindByIdAsync(form.OccupantId);
            if (occupant is null || !await _users.IsInRoleAsync(occupant, Roles.Occupant))
                ModelState.AddModelError(nameof(form.OccupantId), "Choose the occupant who should get notice.");
        }

        if (!ModelState.IsValid)
        {
            form.Occupants = await OccupantOptions();
            return View(form);
        }

        var listing = new Listing
        {
            AgentId = AgentId,   // set by the server from the login, never from the form
            Title = form.Title.Trim(), Suburb = form.Suburb.Trim(),
            Price = form.Price, Bedrooms = form.Bedrooms,
            IsTenanted = form.IsTenanted,
            OccupantId = form.IsTenanted ? form.OccupantId : null,
            NoticeHours = form.NoticeHours,
            Notes = string.IsNullOrWhiteSpace(form.Notes) ? null : form.Notes.Trim(),
            CreatedAt = SaClock.Now
        };
        Db.Listings.Add(listing);
        await Db.SaveChangesAsync();

        TempData["Success"] = "Listing saved. Now add some viewing windows.";
        return RedirectToAction(nameof(Details), new { id = listing.Id });
    }

    public async Task<IActionResult> Details(int id)
    {
        var listing = await Db.Listings.AsNoTracking()
            .Include(l => l.Windows)
            .FirstOrDefaultAsync(l => l.Id == id && l.AgentId == AgentId);   // ownership check
        return listing is null ? NotFound() : View(listing);
    }

    [HttpPost]
    public async Task<IActionResult> AddWindow(WindowForm form)
    {
        var listing = await Db.Listings.FirstOrDefaultAsync(l => l.Id == form.ListingId && l.AgentId == AgentId);
        if (listing is null) return NotFound();

        var start = form.Date.ToDateTime(form.Start);
        var end = form.Date.ToDateTime(form.End);

        if (ModelState.IsValid)
        {
            if (end <= start) ModelState.AddModelError("", "The window must end after it starts.");
            else if ((end - start).TotalMinutes < form.SlotMinutes) ModelState.AddModelError("", "The window is shorter than one slot.");
            else if (start < SaClock.Now) ModelState.AddModelError("", "That window is in the past.");
        }

        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).Where(m => !string.IsNullOrEmpty(m)).DefaultIfEmpty("Check the date and times."));
            return RedirectToAction(nameof(Details), new { id = listing.Id });
        }

        Db.ViewingWindows.Add(new ViewingWindow { ListingId = listing.Id, Start = start, End = end, SlotMinutes = form.SlotMinutes });
        await Db.SaveChangesAsync();
        TempData["Success"] = "Window added.";

        // Warn the agent when the notice period hides some or all of this window from buyers.
        if (listing.IsTenanted)
        {
            var earliest = SaClock.Now.AddHours(listing.NoticeHours);
            if (end <= earliest)
                TempData["Warning"] = $"Buyers can't book this window yet. {listing.Title} needs {listing.NoticeHours} hours' notice, so the earliest bookable time is {earliest.Short()} at {earliest.Time()}.";
            else if (start < earliest)
                TempData["Warning"] = $"Slots before {earliest.Short()} at {earliest.Time()} are hidden from buyers, because this home needs {listing.NoticeHours} hours' notice.";
        }
        return RedirectToAction(nameof(Details), new { id = listing.Id });
    }

    [HttpPost]
    public async Task<IActionResult> DeleteWindow(int id)
    {
        var window = await Db.ViewingWindows.Include(w => w.Listing)
            .FirstOrDefaultAsync(w => w.Id == id && w.Listing.AgentId == AgentId);   // ownership check
        if (window is null) return NotFound();

        var listingId = window.ListingId;
        Db.ViewingWindows.Remove(window);
        await Db.SaveChangesAsync();
        return RedirectToAction(nameof(Details), new { id = listingId });
    }

    private async Task<List<SelectListItem>> OccupantOptions() =>
        (await _users.GetUsersInRoleAsync(Roles.Occupant))
            .Select(u => new SelectListItem(u.DisplayName, u.Id))
            .OrderBy(i => i.Text).ToList();
}
