using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Alora.Data;
using Alora.Models;

var builder = WebApplication.CreateBuilder(args);

// The connection string is NOT in the repo for production. In Development it comes from
// appsettings.Development.json (a local SQLite file). In production it comes from appsettings.Production.json
// (gitignored) or an environment variable called ConnectionStrings__Default.
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Missing connection string 'Default'.");

// Which database engine? SQLite on a laptop (no install needed), SQL Server on the host.
// Chosen by the "Database:Provider" setting, so the same code runs in both places.
var provider = builder.Configuration["Database:Provider"] ?? "SqlServer";
builder.Services.AddDbContext<ApplicationDbContext>(o =>
{
    if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase)) o.UseSqlite(connectionString);
    else o.UseSqlServer(connectionString);
});

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(o =>
    {
        o.Password.RequiredLength = 8;
        o.Password.RequireNonAlphanumeric = false;
        o.User.RequireUniqueEmail = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Account/Login";
    o.AccessDeniedPath = "/Account/Denied";
    o.Cookie.HttpOnly = true;
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
});

builder.Services.AddControllersWithViews(o =>
{
    // Every POST must carry an anti-forgery token (the <form> tag helper adds it for us).
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    // We use explicit [Required] instead of MVC guessing from "string vs string?".
    o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
});

builder.Services.AddHostedService<Alora.Data.DemoDataKeeper>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");

// Create/upgrade the database, then add roles and demo data.
using (var scope = app.Services.CreateScope())
{
    await SeedData.InitialiseAsync(scope.ServiceProvider);
}

app.Run();
