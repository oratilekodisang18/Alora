using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Alora.Data;
using Alora.Helpers;
using Alora.Models;
using Alora.ViewModels;

namespace Alora.Controllers;

public class ContactsController : AgentController
{
    private const int MaxBytes = 1_000_000;   // 1 MB is far more than any agent's contact list
    private const int MaxRows = 2000;

    // Column headings we understand (lower case, letters only). Anything else is skipped and reported.
    private static readonly Dictionary<string, string> Aliases = new()
    {
        ["name"] = "name", ["fullname"] = "name",
        ["email"] = "email", ["emailaddress"] = "email",
        ["birthday"] = "birthday", ["birthdate"] = "birthday", ["dateofbirth"] = "birthday", ["dob"] = "birthday",
        ["notes"] = "notes", ["note"] = "notes"
    };

    public ContactsController(ApplicationDbContext db) : base(db) { }

    // ---------- Contact list ----------

    public async Task<IActionResult> Index()
    {
        var contacts = await Db.Contacts.AsNoTracking()
            .Where(c => c.AgentId == AgentId)          // ownership: only this agent's contacts
            .OrderBy(c => c.Name)
            .ToListAsync();
        return View(contacts);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var contact = await Db.Contacts.FirstOrDefaultAsync(c => c.Id == id && c.AgentId == AgentId);
        if (contact is null) return NotFound();

        // A contact with viewings is part of the booking history, so we keep it.
        if (await Db.Viewings.AnyAsync(v => v.ContactId == id))
        {
            TempData["Error"] = "That contact has viewings on record, so it can't be deleted.";
            return RedirectToAction(nameof(Index));
        }

        Db.Contacts.Remove(contact);
        await Db.SaveChangesAsync();
        TempData["Success"] = "Contact deleted.";
        return RedirectToAction(nameof(Index));
    }

    // ---------- CSV import ----------

    [HttpGet]
    public IActionResult Import() => View();

    // A made-up file the agent (or an assessor) can download and upload straight back.
    // It includes a few deliberately broken rows so the error report has something to show.
    public IActionResult SampleCsv()
    {
        var t = SaClock.Today;
        var m = t.Month.ToString("00");
        var monthName = new DateTime(t.Year, t.Month, 1).ToString("MMMM", CultureInfo.InvariantCulture);
        var csv = string.Join("\n", new[]
        {
            "Name,Email,Birthday,Address,Notes",
            $"Ayanda Sample,ayanda@example.test,1990-{m}-02,1 Example Road,Prefers WhatsApp",
            $"Bongani Sample,bongani@example.test,05/{m}/1985,,",
            $"Cebile Sample,cebile@example.test,9 {monthName},,\"Likes roses, not lilies\"",
            $"Dumisani Sample,dumisani@example.test,1978-{m}-12,,",
            $"Esther Sample,esther@example.test,15/{m}/1992,,",
            $"Farai Sample,farai@example.test,18 {monthName},,Year of birth not known",
            $"Gugu Sample,gugu@example.test,2001-{m}-21,,",
            $"Hendrik Sample,hendrik@example.test,24/{m}/1969,,",
            $"Imani Sample,imani@example.test,1995-{m}-27,,",
            $"Jabu Sample,jabu@example.test,28 {monthName},,",
            "Broken Date Sample,brokendate@example.test,31/02/1990,,",
            $"Missing Email Sample,,1988-{m}-10,,",
            $"Bad Email Sample,not-an-email,15/{m}/1985,,",
            $"Repeat Sample,ayanda@example.test,1990-{m}-02,,"
        }) + "\n";
        return File(Encoding.UTF8.GetBytes(csv), "text/csv", "alora-sample-contacts.csv");
    }

    [HttpPost, RequestSizeLimit(1_200_000)]
    public async Task<IActionResult> Import(IFormFile? file)
    {
        // 1. Checks on the file itself, before we read a single row.
        if (file is null || file.Length == 0) return Fail("Choose a CSV file first.");
        if (file.Length > MaxBytes) return Fail("That file is bigger than 1 MB, which is far too large for a contact list. Check you picked the right file.");
        if (!string.Equals(Path.GetExtension(file.FileName), ".csv", StringComparison.OrdinalIgnoreCase))
            return Fail("Only .csv files are accepted. In Excel or Google Sheets use Save as or Download as CSV.");

        string text;
        using (var ms = new MemoryStream())
        {
            await file.CopyToAsync(ms);
            text = Decode(ms.ToArray());
        }
        if (text.Contains('\0')) return Fail("That doesn't look like a plain text CSV file.");

        // 2. Read the rows and find the heading row.
        var rows = SimpleCsv.Parse(text, SimpleCsv.DetectDelimiter(text), out var unclosedQuote);
        if (unclosedQuote) return Fail("A quote mark in the file is never closed, so the rest can't be read. Check the last row that looks odd.");

        var headerIndex = rows.FindIndex(r => r.Any(f => !string.IsNullOrWhiteSpace(f)));
        if (headerIndex < 0) return Fail("The file is empty.");
        if (rows.Count - headerIndex - 1 > MaxRows) return Fail($"That file has more than {MaxRows} rows. Split it into smaller files.");

        var columns = MapColumns(rows[headerIndex], out var skippedColumns);
        var missing = new[] { "name", "email", "birthday" }.Where(f => !columns.ContainsKey(f)).ToList();
        if (missing.Count > 0)
            return Fail($"The first row needs these column headings: {string.Join(", ", missing)}.");

        // 3. Check every row on its own. A bad row is reported and skipped, it never stops the others.
        var result = new ImportResult { FileName = Path.GetFileName(file.FileName), SkippedColumns = skippedColumns };
        void Problem(int row, string message) => result.Problems.Add(new RowProblem(row, message));
        string Cell(List<string> r, string field) =>
            columns.TryGetValue(field, out var i) && i < r.Count ? r[i].Trim() : "";

        var valid = new List<(string Name, string Email, int Month, int Day, int? Year, string Notes)>();
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        for (var i = headerIndex + 1; i < rows.Count; i++)
        {
            var r = rows[i];
            var rowNo = i + 1;                                    // matches the row number in Excel
            if (r.All(string.IsNullOrWhiteSpace)) continue;       // ignore blank lines
            result.RowsRead++;

            var name = Cell(r, "name");
            var email = Cell(r, "email").ToLowerInvariant();
            var birthday = Cell(r, "birthday");
            var notes = Cell(r, "notes");

            if (name.Length == 0) { Problem(rowNo, "Name is missing."); continue; }
            if (name.Length > 80) { Problem(rowNo, "Name is longer than 80 characters."); continue; }
            if (email.Length == 0) { Problem(rowNo, "Email is missing."); continue; }
            if (email.Length > 120 || !new EmailAddressAttribute().IsValid(email))
            { Problem(rowNo, $"'{Shorten(email)}' doesn't look like an email address."); continue; }
            if (birthday.Length == 0) { Problem(rowNo, "Birthday is missing."); continue; }
            if (!Birthdays.TryParse(birthday, out var month, out var day, out var year))
            { Problem(rowNo, $"'{Shorten(birthday)}' isn't a date we can read. Use 1990-03-14, 14/03/1990 or 14 March."); continue; }
            if (notes.Length > 200) { Problem(rowNo, "Notes are longer than 200 characters."); continue; }
            if (seen.TryGetValue(email, out var firstRow))
            { Problem(rowNo, $"Same email as row {firstRow}, so this row was skipped."); continue; }

            seen[email] = rowNo;
            valid.Add((name, email, month, day, year, notes));
        }

        // 4. Save. Same email for the same agent = update that contact. New email = add a contact.
        var existing = (await Db.Contacts.Where(c => c.AgentId == AgentId).ToListAsync())
            .ToDictionary(c => c.Email, StringComparer.OrdinalIgnoreCase);

        foreach (var v in valid)
        {
            if (existing.TryGetValue(v.Email, out var contact))
            {
                contact.Name = v.Name;
                contact.BirthMonth = v.Month; contact.BirthDayOfMonth = v.Day; contact.BirthYear = v.Year;
                if (v.Notes.Length > 0) contact.Notes = v.Notes;   // a blank note never wipes an existing one
                result.Updated++;
            }
            else
            {
                Db.Contacts.Add(new Contact
                {
                    AgentId = AgentId,   // set by the server from the login, never from the file
                    Name = v.Name, Email = v.Email,
                    BirthMonth = v.Month, BirthDayOfMonth = v.Day, BirthYear = v.Year,
                    Notes = v.Notes.Length > 0 ? v.Notes : null,
                    Source = ContactSource.Csv, CreatedAt = SaClock.Now
                });
                result.Added++;
            }
        }
        await Db.SaveChangesAsync();

        return View("ImportResult", result);
    }

    // ---------- Birthday calendar ----------

    public async Task<IActionResult> Calendar(int? year, int? month)
    {
        var today = SaClock.Today;
        var y = Math.Clamp(year ?? today.Year, 2000, 2100);
        var m = Math.Clamp(month ?? today.Month, 1, 12);

        var contacts = await Db.Contacts.AsNoTracking()
            .Where(c => c.AgentId == AgentId && c.BirthMonth == m && c.BirthDayOfMonth != null)
            .ToListAsync();

        var items = contacts
            .Select(c => new BirthdayItem(c, c.BirthdayIn(y)!.Value, c.AgeIn(y)))
            .OrderBy(i => i.Date).ThenBy(i => i.Contact.Name)
            .ToList();

        // Build the grid. Weeks start on Monday, so Monday = 0 ... Sunday = 6.
        var first = new DateOnly(y, m, 1);
        var cells = new List<CalendarCell>();
        for (var pad = 0; pad < ((int)first.DayOfWeek + 6) % 7; pad++)
            cells.Add(new CalendarCell(null, new List<BirthdayItem>(), false));
        for (var d = 1; d <= DateTime.DaysInMonth(y, m); d++)
        {
            var date = new DateOnly(y, m, d);
            cells.Add(new CalendarCell(date, items.Where(i => i.Date == date).ToList(), date == today));
        }
        while (cells.Count % 7 != 0)
            cells.Add(new CalendarCell(null, new List<BirthdayItem>(), false));

        var prev = first.AddMonths(-1);
        var next = first.AddMonths(1);
        return View(new CalendarViewModel
        {
            Year = y, Month = m,
            Title = first.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
            MonthName = first.ToString("MMMM", CultureInfo.InvariantCulture),
            Weeks = cells.Chunk(7).Select(w => w.ToList()).ToList(),
            Items = items,
            PrevYear = prev.Year, PrevMonth = prev.Month,
            NextYear = next.Year, NextMonth = next.Month
        });
    }

    // ---------- helpers ----------

    private IActionResult Fail(string message)
    {
        ModelState.AddModelError(string.Empty, message);
        return View("Import");
    }

    // Newer files are UTF-8. Older Excel "CSV" files are Windows-1252, where UTF-8 decoding fails,
    // so we fall back to that. Names like "Zoë" then still come through correctly.
    private static string Decode(byte[] bytes)
    {
        string s;
        try { s = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes); }
        catch (DecoderFallbackException) { s = Encoding.Latin1.GetString(bytes); }
        return s.TrimStart('\uFEFF');   // drop the invisible marker Excel sometimes adds
    }

    private static Dictionary<string, int> MapColumns(List<string> header, out List<string> skipped)
    {
        var map = new Dictionary<string, int>();
        skipped = new List<string>();
        for (var i = 0; i < header.Count; i++)
        {
            var raw = header[i].Trim();
            var key = new string(raw.ToLowerInvariant().Where(char.IsLetter).ToArray());
            if (key.Length == 0) continue;
            if (Aliases.TryGetValue(key, out var field) && !map.ContainsKey(field)) map[field] = i;
            else skipped.Add(Shorten(raw));   // e.g. Address: we don't store it
        }
        return map;
    }

    private static string Shorten(string s) => s.Length <= 40 ? s : s[..40] + "...";
}
