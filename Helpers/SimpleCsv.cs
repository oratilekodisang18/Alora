using System.Text;

namespace Alora.Helpers;

// A small CSV reader, written by hand so every line can be explained.
// It handles quoted fields ("Likes roses, not lilies"), a doubled quote ("") inside quotes,
// and both Windows and Mac line endings.
public static class SimpleCsv
{
    // Excel in some regions (including some South African setups) saves CSVs with semicolons.
    // If the heading row has more semicolons than commas, we use semicolons.
    public static char DetectDelimiter(string text)
    {
        var firstLine = text.Split('\n')[0];
        return firstLine.Count(c => c == ';') > firstLine.Count(c => c == ',') ? ';' : ',';
    }

    public static List<List<string>> Parse(string text, char delimiter, out bool unclosedQuote)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else inQuotes = false;
                }
                else field.Append(c);
            }
            else if (c == '"') inQuotes = true;
            else if (c == delimiter) { row.Add(field.ToString()); field.Clear(); }
            else if (c == '\r') { /* ignored: the \n that follows ends the row */ }
            else if (c == '\n')
            {
                row.Add(field.ToString()); field.Clear();
                rows.Add(row); row = new List<string>();
            }
            else field.Append(c);
        }

        if (field.Length > 0 || row.Count > 0) { row.Add(field.ToString()); rows.Add(row); }
        unclosedQuote = inQuotes;
        return rows;
    }
}
