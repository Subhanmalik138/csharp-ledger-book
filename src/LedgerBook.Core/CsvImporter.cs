using System.Globalization;

namespace LedgerBook.Core;

public sealed record CsvImportResult(int EntriesPosted, IReadOnlyList<string> Errors);

/// <summary>
/// Imports journal entries from a CSV file. Columns:
/// <c>date,description,reference,account,debit,credit</c> — one row per entry
/// line; rows sharing the same date + description + reference are grouped
/// into one journal entry. Quoted fields and embedded commas are handled.
/// Bad rows are reported and skipped; valid entries are posted.
/// </summary>
public static class CsvImporter
{
    public static CsvImportResult Import(Book book, string path)
    {
        if (!File.Exists(path))
            throw new LedgerException($"CSV file '{path}' does not exist.");

        var errors = new List<string>();
        var posted = 0;
        var groups = new Dictionary<string, (DateOnly Date, string Description, string? Reference, List<EntryLine> Lines)>();

        var lines = File.ReadAllLines(path);
        var start = 0;
        if (lines.Length > 0 && lines[0].TrimStart().StartsWith("date,", StringComparison.OrdinalIgnoreCase))
            start = 1;

        for (var i = start; i < lines.Length; i++)
        {
            var raw = lines[i];
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var lineNo = i + 1;
            string[] fields;
            try
            {
                fields = SplitCsvLine(raw);
            }
            catch (LedgerException ex)
            {
                errors.Add($"Line {lineNo}: {ex.Message}");
                continue;
            }

            if (fields.Length != 6)
            {
                errors.Add($"Line {lineNo}: expected 6 columns (date,description,reference,account,debit,credit), got {fields.Length}.");
                continue;
            }

            if (!DateOnly.TryParseExact(fields[0].Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var date))
            {
                errors.Add($"Line {lineNo}: date '{fields[0]}' is not yyyy-MM-dd.");
                continue;
            }
            if (!decimal.TryParse(fields[4].Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var debit)
                || !decimal.TryParse(fields[5].Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var credit))
            {
                errors.Add($"Line {lineNo}: debit/credit are not numbers.");
                continue;
            }

            var key = $"{date:yyyy-MM-dd}|{fields[1].Trim()}|{fields[2].Trim()}";
            if (!groups.TryGetValue(key, out var group))
            {
                group = (date, fields[1].Trim(), string.IsNullOrWhiteSpace(fields[2]) ? null : fields[2].Trim(), new List<EntryLine>());
                groups[key] = group;
            }
            group.Lines.Add(new EntryLine { AccountCode = fields[3].Trim(), Debit = debit, Credit = credit });
        }

        foreach (var group in groups.Values)
        {
            try
            {
                book.PostEntry(new JournalEntry
                {
                    Id = Guid.NewGuid(),
                    Date = group.Date,
                    Description = group.Description,
                    Reference = group.Reference,
                    Lines = group.Lines
                });
                posted++;
            }
            catch (LedgerException ex)
            {
                errors.Add($"Entry '{group.Description}' ({group.Date:yyyy-MM-dd}): {ex.Message}");
            }
        }

        return new CsvImportResult(posted, errors);
    }

    /// <summary>Minimal RFC 4180 line splitter: quotes, doubled quotes, commas.</summary>
    internal static string[] SplitCsvLine(string line)
    {
        var fields = new List<string>();
        var current = new System.Text.StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"') { current.Append('"'); i++; }
                    else inQuotes = false;
                }
                else current.Append(c);
            }
            else if (c == '"') inQuotes = true;
            else if (c == ',') { fields.Add(current.ToString()); current.Clear(); }
            else current.Append(c);
        }
        if (inQuotes)
            throw new LedgerException("Unterminated quoted field.");
        fields.Add(current.ToString());
        return fields.ToArray();
    }
}
