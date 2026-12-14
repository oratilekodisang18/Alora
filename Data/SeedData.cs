using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Alora.Helpers;
using Alora.Models;

namespace Alora.Data;

public static class SeedData
{
    public static async Task InitialiseAsync(IServiceProvider sp)
    {
        var db = sp.GetRequiredService<ApplicationDbContext>();
        // Creates the tables if the database is empty. Simple and works on SQLite and SQL Server.
        // (If we change the model during development, delete the .db file and restart.)
        await db.Database.EnsureCreatedAsync();

        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));

        // Demo accounts only exist if a password is configured. No password in code.
        var password = sp.GetRequiredService<IConfiguration>()["Seed:DemoPassword"];
        if (string.IsNullOrWhiteSpace(password)) return;

        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var agent = await EnsureUser(users, "agent@alora.test", "Demo Agent", Roles.Agent, password);
        var buyer = await EnsureUser(users, "buyer@alora.test", "Demo Buyer", Roles.Buyer, password);
        var tenant = await EnsureUser(users, "tenant@alora.test", "Demo Tenant", Roles.Occupant, password);

        if (await db.Listings.AnyAsync()) return;   // already seeded

        var now = SaClock.Now;
        var today = now.Date;

        var jacaranda = new Listing
        {
            AgentId = agent.Id, Title = "Jacaranda Court, Unit 4", Suburb = "Northgate Ridge",
            Price = 1_450_000, Bedrooms = 2, IsTenanted = true, OccupantId = tenant.Id, NoticeHours = 48,
            Notes = "Tenant works from home, so group viewings into one visit.", CreatedAt = now
        };
        var willow = new Listing
        {
            AgentId = agent.Id, Title = "12 Willow Lane", Suburb = "Oakmont Park",
            Price = 2_890_000, Bedrooms = 3, IsTenanted = false, CreatedAt = now
        };
        db.Listings.AddRange(jacaranda, willow);
        await db.SaveChangesAsync();

        db.ViewingWindows.AddRange(
            new ViewingWindow { ListingId = jacaranda.Id, Start = today.AddHours(10), End = today.AddHours(12), SlotMinutes = 30 },
            new ViewingWindow { ListingId = jacaranda.Id, Start = today.AddDays(3).AddHours(14), End = today.AddDays(3).AddHours(17), SlotMinutes = 30 },
            new ViewingWindow { ListingId = jacaranda.Id, Start = today.AddDays(4).AddHours(9), End = today.AddDays(4).AddHours(11), SlotMinutes = 30 },
            new ViewingWindow { ListingId = willow.Id, Start = today.AddHours(9), End = today.AddHours(11), SlotMinutes = 30 },
            new ViewingWindow { ListingId = willow.Id, Start = today.AddDays(1).AddHours(10), End = today.AddDays(1).AddHours(13), SlotMinutes = 30 },
            new ViewingWindow { ListingId = willow.Id, Start = today.AddDays(2).AddHours(15), End = today.AddDays(2).AddHours(17), SlotMinutes = 30 });

        // Made-up people only. Surnames are "Sample" and emails end in .test so nothing can be mistaken for real data.
        Contact C(string name, string email, ContactSource src, int? bdayOffsetDays = null, int? bdayYear = null)
        {
            var c = new Contact { AgentId = agent.Id, Name = name, Email = email, Source = src, CreatedAt = now };
            if (bdayOffsetDays is int o)
            {
                var d = today.AddDays(o);
                c.BirthMonth = d.Month; c.BirthDayOfMonth = d.Day; c.BirthYear = bdayYear;
            }
            return c;
        }

        var thabo = C("Thabo Sample", "thabo@example.test", ContactSource.Buyer);
        var karabo = C("Karabo Sample", "karabo@example.test", ContactSource.Buyer);
        var mia = C("Mia Sample", "mia@example.test", ContactSource.Buyer);
        var demoBuyer = C("Demo Buyer", buyer.Email!, ContactSource.Buyer);

        db.Contacts.AddRange(thabo, karabo, mia, demoBuyer,
            C("Naledi Sample", "naledi@example.test", ContactSource.Csv, 0, 1992),
            C("Pieter Sample", "pieter@example.test", ContactSource.Csv, 3, 1984),
            C("Amahle Sample", "amahle@example.test", ContactSource.Csv, 6, 1996),
            C("Johan Sample", "johan@example.test", ContactSource.Csv, 9),
            C("Zinhle Sample", "zinhle@example.test", ContactSource.Csv, -4, 1988),
            C("Lwazi Sample", "lwazi@example.test", ContactSource.Csv, 25, 1996));
        await db.SaveChangesAsync();

        // Today: two Willow Lane viewings back to back, and one Jacaranda viewing the tenant has confirmed.
        var v1 = new Viewing { Listing = willow, Contact = karabo, StartsAt = today.AddHours(9).AddMinutes(30), Finance = FinanceStatus.BondApproved, Timeline = MoveTimeline.WithinMonth, CreatedAt = now };
        var v2 = new Viewing { Listing = willow, Contact = mia, StartsAt = today.AddHours(10), Finance = FinanceStatus.Cash, Timeline = MoveTimeline.OneToThree, CreatedAt = now };
        var v3 = new Viewing
        {
            Listing = jacaranda, Contact = thabo, StartsAt = today.AddHours(11), Finance = FinanceStatus.BondInProgress, Timeline = MoveTimeline.WithinMonth, CreatedAt = now,
            Notice = new OccupantNotice { OccupantId = tenant.Id, SentAt = now.AddDays(-3), Response = NoticeResponse.Confirmed, RespondedAt = now.AddDays(-2) }
        };
        // Later: one the tenant hasn't answered, one they can't do, and one the demo buyer booked.
        var v4 = new Viewing
        {
            Listing = jacaranda, Contact = mia, StartsAt = today.AddDays(3).AddHours(14).AddMinutes(30), Finance = FinanceStatus.Cash, Timeline = MoveTimeline.OneToThree, CreatedAt = now,
            Notice = new OccupantNotice { OccupantId = tenant.Id, SentAt = now }
        };
        var v5 = new Viewing
        {
            Listing = jacaranda, Contact = karabo, StartsAt = today.AddDays(4).AddHours(9), Finance = FinanceStatus.BondApproved, Timeline = MoveTimeline.WithinMonth, CreatedAt = now,
            Notice = new OccupantNotice { OccupantId = tenant.Id, SentAt = now.AddDays(-1), Response = NoticeResponse.Declined, RespondedAt = now, DeclineReason = "Tenant is away that morning." }
        };
        var v6 = new Viewing { Listing = willow, Contact = demoBuyer, Buyer = buyer, StartsAt = today.AddDays(1).AddHours(10), Finance = FinanceStatus.BondApproved, Timeline = MoveTimeline.OneToThree, CreatedAt = now };

        db.Viewings.AddRange(v1, v2, v3, v4, v5, v6);
        await db.SaveChangesAsync();
    }

    public const string DemoAgentEmail = "agent@alora.test";
    public const string DemoTenantEmail = "tenant@alora.test";

    // Keeps the DEMO agent's data fresh, so an assessor who opens the site days later still sees open
    // viewing times, viewings today and birthdays this month. It only adds data or moves the six seeded
    // birthday contacts. It never deletes anything and never touches any other agent's data.
    public static async Task RefreshAsync(ApplicationDbContext db, CancellationToken ct = default)
    {
        var agent = await db.Users.FirstOrDefaultAsync(u => u.Email == DemoAgentEmail, ct);
        if (agent is null) return;

        var now = SaClock.Now;
        var today = now.Date;
        var tomorrow = today.AddDays(1);

        var listings = await db.Listings.Where(l => l.AgentId == agent.Id).Include(l => l.Windows).ToListAsync(ct);
        var jacaranda = listings.FirstOrDefault(l => l.Title == "Jacaranda Court, Unit 4");
        var willow = listings.FirstOrDefault(l => l.Title == "12 Willow Lane");
        var tenant = await db.Users.FirstOrDefaultAsync(u => u.Email == DemoTenantEmail, ct);
        var contacts = await db.Contacts.Where(c => c.AgentId == agent.Id).ToListAsync(ct);
        Contact? Find(string email) => contacts.FirstOrDefault(c => c.Email == email);

        async Task<bool> SlotFree(Listing l, DateTime t) =>
            !await db.Viewings.AnyAsync(v => v.ListingId == l.Id && v.StartsAt == t && v.Status == ViewingStatus.Booked, ct);

        // 1. Keep a viewing window open on every one of the next 14 days (unless a window already exists that day).
        foreach (var (listing, startHour, endHour) in new[] { (willow, 10, 13), (jacaranda, 14, 17) })
        {
            if (listing is null) continue;
            for (var i = 0; i < 14; i++)
            {
                var day = today.AddDays(i);
                if (listing.Windows.Any(w => w.Start.Date == day)) continue;
                db.ViewingWindows.Add(new ViewingWindow { ListingId = listing.Id, Start = day.AddHours(startHour), End = day.AddHours(endHour), SlotMinutes = 30 });
            }
        }

        // 2. If nothing is booked today, put a few viewings on today's page.
        var anyToday = await db.Viewings.AnyAsync(v => v.Listing.AgentId == agent.Id && v.StartsAt >= today && v.StartsAt < tomorrow, ct);
        if (!anyToday && willow is not null && jacaranda is not null && tenant is not null
            && Find("karabo@example.test") is { } karabo && Find("mia@example.test") is { } mia && Find("thabo@example.test") is { } thabo)
        {
            var t1 = today.AddHours(9).AddMinutes(30);
            var t2 = today.AddHours(10);
            var t3 = today.AddHours(11);
            if (await SlotFree(willow, t1))
                db.Viewings.Add(new Viewing { Listing = willow, Contact = karabo, StartsAt = t1, Finance = FinanceStatus.BondApproved, Timeline = MoveTimeline.WithinMonth, CreatedAt = now });
            if (await SlotFree(willow, t2))
                db.Viewings.Add(new Viewing { Listing = willow, Contact = mia, StartsAt = t2, Finance = FinanceStatus.Cash, Timeline = MoveTimeline.OneToThree, CreatedAt = now });
            if (await SlotFree(jacaranda, t3))
                db.Viewings.Add(new Viewing
                {
                    Listing = jacaranda, Contact = thabo, StartsAt = t3, Finance = FinanceStatus.BondInProgress, Timeline = MoveTimeline.WithinMonth, CreatedAt = now,
                    Notice = new OccupantNotice { OccupantId = tenant.Id, SentAt = now.AddDays(-3), Response = NoticeResponse.Confirmed, RespondedAt = now.AddDays(-2) }
                });
        }

        // 3. If no upcoming viewing has a notice at all, add one the tenant hasn't answered and one they declined,
        //    so the "Needs you" strip has something to show.
        var anyUpcomingNotice = await db.Viewings.AnyAsync(v => v.Listing.AgentId == agent.Id && v.Status == ViewingStatus.Booked && v.StartsAt >= now && v.Notice != null, ct);
        if (!anyUpcomingNotice && jacaranda is not null && tenant is not null
            && Find("mia@example.test") is { } mia2 && Find("karabo@example.test") is { } karabo2)
        {
            var pendingAt = today.AddDays(3).AddHours(14).AddMinutes(30);
            var declinedAt = today.AddDays(4).AddHours(9);
            if (await SlotFree(jacaranda, pendingAt))
                db.Viewings.Add(new Viewing
                {
                    Listing = jacaranda, Contact = mia2, StartsAt = pendingAt, Finance = FinanceStatus.Cash, Timeline = MoveTimeline.OneToThree, CreatedAt = now,
                    Notice = new OccupantNotice { OccupantId = tenant.Id, SentAt = now }
                });
            if (await SlotFree(jacaranda, declinedAt))
                db.Viewings.Add(new Viewing
                {
                    Listing = jacaranda, Contact = karabo2, StartsAt = declinedAt, Finance = FinanceStatus.BondApproved, Timeline = MoveTimeline.WithinMonth, CreatedAt = now,
                    Notice = new OccupantNotice { OccupantId = tenant.Id, SentAt = now.AddDays(-1), Response = NoticeResponse.Declined, RespondedAt = now, DeclineReason = "Tenant is away that morning." }
                });
        }

        // 4. Move the six seeded birthday contacts so they fall around today, whatever today is.
        var offsets = new Dictionary<string, (int Days, int? Year)>
        {
            ["naledi@example.test"] = (0, 1992), ["pieter@example.test"] = (3, 1984), ["amahle@example.test"] = (6, 1996),
            ["johan@example.test"] = (9, null), ["zinhle@example.test"] = (-4, 1988), ["lwazi@example.test"] = (25, 1996)
        };
        foreach (var (email, o) in offsets)
        {
            var contact = Find(email);
            if (contact is null) continue;
            var d = today.AddDays(o.Days);
            contact.BirthMonth = d.Month; contact.BirthDayOfMonth = d.Day; contact.BirthYear = o.Year;
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task<ApplicationUser> EnsureUser(UserManager<ApplicationUser> users, string email, string name, string role, string password)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = name };
            var result = await users.CreateAsync(user, password);
            if (!result.Succeeded)
                throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
            await users.AddToRoleAsync(user, role);
        }
        return user;
    }
}
