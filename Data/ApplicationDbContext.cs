using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Alora.Models;

namespace Alora.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Listing> Listings => Set<Listing>();
    public DbSet<ViewingWindow> ViewingWindows => Set<ViewingWindow>();
    public DbSet<Viewing> Viewings => Set<Viewing>();
    public DbSet<OccupantNotice> OccupantNotices => Set<OccupantNotice>();
    public DbSet<Contact> Contacts => Set<Contact>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<Listing>(e =>
        {
            e.HasIndex(x => x.PublicCode).IsUnique();
            e.HasOne(x => x.Agent).WithMany().HasForeignKey(x => x.AgentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Occupant).WithMany().HasForeignKey(x => x.OccupantId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ViewingWindow>(e =>
            e.HasOne(x => x.Listing).WithMany(l => l.Windows).HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.Cascade));

        b.Entity<Viewing>(e =>
        {
            e.HasOne(x => x.Listing).WithMany(l => l.Viewings).HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Contact).WithMany().HasForeignKey(x => x.ContactId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Buyer).WithMany().HasForeignKey(x => x.BuyerId).OnDelete(DeleteBehavior.Restrict);

            // The database itself refuses two ACTIVE bookings for the same listing and time.
            // (Status 0 = Booked, so a cancelled slot can be booked again.) This is what stops
            // two buyers grabbing the same slot at the same moment.
            e.HasIndex(x => new { x.ListingId, x.StartsAt }).IsUnique().HasFilter("[Status] = 0");
        });

        b.Entity<OccupantNotice>(e =>
        {
            e.HasIndex(x => x.ViewingId).IsUnique();
            e.HasOne(x => x.Viewing).WithOne(v => v.Notice).HasForeignKey<OccupantNotice>(x => x.ViewingId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Occupant).WithMany().HasForeignKey(x => x.OccupantId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Contact>(e =>
        {
            // One contact per email per agent. Agents never share contacts.
            e.HasIndex(x => new { x.AgentId, x.Email }).IsUnique();
            e.HasOne(x => x.Agent).WithMany().HasForeignKey(x => x.AgentId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
