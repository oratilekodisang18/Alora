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
        Contact C(string name, string email, ContactSource src, int? bdayOffsetDays = null, int bdayYear = 1992) =>
            new()
            {
                AgentId = agent.Id, Name = name, Email = email, Source = src, CreatedAt = now,
                Birthday = bdayOffsetDays is null ? null : BirthdayAt(today, bdayOffsetDays.Value, bdayYear)
            };

        var thabo = C("Thabo Sample", "thabo@example.test", ContactSource.Buyer);
        var karabo = C("Karabo Sample", "karabo@example.test", ContactSource.Buyer);
        var mia = C("Mia Sample", "mia@example.test", ContactSource.Buyer);
        var demoBuyer = C("Demo Buyer", buyer.Email!, ContactSource.Buyer);

        db.Contacts.AddRange(thabo, karabo, mia, demoBuyer,
            C("Naledi Sample", "naledi@example.test", ContactSource.Csv, 0, 1992),
            C("Pieter Sample", "pieter@example.test", ContactSource.Csv, 3, 1984),
            C("Amahle Sample", "amahle@example.test", ContactSource.Csv, 6, 1996),
            C("Johan Sample", "johan@example.test", ContactSource.Csv, 9, 1980),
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

    // Leap years only (1980, 1984 ...) so any day, even 29 Feb, is a valid date.
    private static DateOnly BirthdayAt(DateTime today, int offsetDays, int year)
    {
        var d = today.AddDays(offsetDays);
        return new DateOnly(year, d.Month, d.Day);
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
