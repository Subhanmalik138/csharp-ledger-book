using System.Globalization;
using LedgerBook.Core;

/// <summary>ledger — double-entry bookkeeping from the terminal.</summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            PrintUsage();
            return 1;
        }
        try
        {
            return args[0] switch
            {
                "init" => Init(args),
                "account" => AccountCommand(args),
                "entry" => EntryCommand(args),
                "report" => ReportCommand(args),
                "ledger" => LedgerCommand(args),
                "import" => ImportCommand(args),
                _ => Unknown(args[0])
            };
        }
        catch (LedgerException ex)
        {
            Console.Error.WriteLine($"error: {ex.Message}");
            return 2;
        }
    }

    // ---------- commands ----------

    private static int Init(string[] args)
    {
        var opts = Opts(args, 1);
        var file = Require(opts, "--file");
        var name = opts.GetValueOrDefault("--name", "LedgerBook");
        var currency = opts.GetValueOrDefault("--currency", "USD");
        JsonBookStore.CreateNew(name, currency, file);
        Console.WriteLine($"Created book '{name}' ({currency.ToUpperInvariant()}) at {file}");
        return 0;
    }

    private static int AccountCommand(string[] args)
    {
        var sub = args.Length > 1 ? args[1] : "";
        var opts = Opts(args, 2);
        var file = Require(opts, "--file");
        var book = JsonBookStore.Load(file);
        switch (sub)
        {
            case "add":
            {
                if (!Enum.TryParse<AccountType>(Require(opts, "--type"), ignoreCase: true, out var type))
                    throw new LedgerException("Type must be Asset, Liability, Equity, Revenue or Expense.");
                book.AddAccount(new Account
                {
                    Code = Require(opts, "--code"),
                    Name = Require(opts, "--name"),
                    Type = type,
                    ParentCode = opts.GetValueOrDefault("--parent"),
                    Description = opts.GetValueOrDefault("--desc")
                });
                JsonBookStore.Save(book, file);
                Console.WriteLine($"Added account {opts["--code"]} ({type}).");
                return 0;
            }
            case "list":
                Console.WriteLine($"{"Code",-8} {"Type",-10} Name");
                foreach (var a in book.Accounts.OrderBy(a => a.Code))
                    Console.WriteLine($"{a.Code,-8} {a.Type,-10} {a.Name}{(a.IsActive ? "" : "  [inactive]")}");
                return 0;
            default:
                Console.Error.WriteLine("usage: ledger account <add|list> --file <book.json> ...");
                return 1;
        }
    }

    private static int EntryCommand(string[] args)
    {
        var sub = args.Length > 1 ? args[1] : "";
        var opts = Opts(args, 2);
        var file = Require(opts, "--file");
        var book = JsonBookStore.Load(file);
        switch (sub)
        {
            case "add":
            {
                var lines = new List<EntryLine>();
                foreach (var raw in OptsMulti(args, "--line"))
                {
                    var parts = raw.Split(':');
                    if (parts.Length != 3 || !decimal.TryParse(parts[2], NumberStyles.Number, CultureInfo.InvariantCulture, out var amount))
                        throw new LedgerException($"Bad --line '{raw}'. Use CODE:Dr:amount or CODE:Cr:amount.");
                    lines.Add(parts[1].Equals("Dr", StringComparison.OrdinalIgnoreCase)
                        ? new EntryLine { AccountCode = parts[0], Debit = amount, Credit = 0m }
                        : parts[1].Equals("Cr", StringComparison.OrdinalIgnoreCase)
                            ? new EntryLine { AccountCode = parts[0], Debit = 0m, Credit = amount }
                            : throw new LedgerException($"Bad --line '{raw}': side must be Dr or Cr."));
                }
                var entry = book.PostEntry(new JournalEntry
                {
                    Id = Guid.NewGuid(),
                    Date = ParseDate(Require(opts, "--date")),
                    Description = Require(opts, "--desc"),
                    Reference = opts.GetValueOrDefault("--ref"),
                    Lines = lines
                });
                JsonBookStore.Save(book, file);
                Console.WriteLine($"Posted entry {entry.Id} — Dr {entry.TotalDebits:0.00} = Cr {entry.TotalCredits:0.00}.");
                return 0;
            }
            case "list":
                Console.WriteLine($"{"Date",-11} {"Id",-36} Description");
                foreach (var e in book.Entries.OrderBy(e => e.Date))
                    Console.WriteLine($"{e.Date:yyyy-MM-dd}  {e.Id} {e.Description}{(e.IsReversed ? "  [reversed]" : "")}");
                return 0;
            case "reverse":
            {
                var reversal = book.ReverseEntry(
                    Guid.Parse(Require(opts, "--id")),
                    ParseDate(Require(opts, "--date")),
                    opts.GetValueOrDefault("--desc"));
                JsonBookStore.Save(book, file);
                Console.WriteLine($"Reversed as entry {reversal.Id}.");
                return 0;
            }
            default:
                Console.Error.WriteLine("usage: ledger entry <add|list|reverse> --file <book.json> ...");
                return 1;
        }
    }

    private static int ReportCommand(string[] args)
    {
        var sub = args.Length > 1 ? args[1] : "";
        var opts = Opts(args, 2);
        var file = Require(opts, "--file");
        var book = JsonBookStore.Load(file);
        switch (sub)
        {
            case "trial-balance":
            {
                var tb = Reports.TrialBalance(book, OptDate(opts, "--as-of"));
                Console.WriteLine($"Trial Balance — {book.Name} as of {tb.AsOf:yyyy-MM-dd}");
                Console.WriteLine($"{"Code",-8} {"Account",-28} {"Debit",12} {"Credit",12}");
                foreach (var r in tb.Rows)
                    Console.WriteLine($"{r.Code,-8} {r.Name,-28} {r.Debit,12:0.00} {r.Credit,12:0.00}");
                Console.WriteLine($"{"",-8} {"TOTAL",-28} {tb.TotalDebits,12:0.00} {tb.TotalCredits,12:0.00}");
                Console.WriteLine(tb.Balanced ? "Balanced." : "OUT OF BALANCE — this should never happen.");
                return tb.Balanced ? 0 : 3;
            }
            case "income":
            {
                var from = ParseDate(Require(opts, "--from"));
                var to = ParseDate(Require(opts, "--to"));
                var st = Reports.IncomeStatement(book, from, to);
                Console.WriteLine($"Income Statement — {book.Name} {from:yyyy-MM-dd} to {to:yyyy-MM-dd}");
                Console.WriteLine("Revenue");
                foreach (var r in st.Revenue) Console.WriteLine($"  {r.Code,-6} {r.Name,-28} {r.Amount,12:0.00}");
                Console.WriteLine($"  {"Total revenue",-35} {st.TotalRevenue,12:0.00}");
                Console.WriteLine("Expenses");
                foreach (var r in st.Expenses) Console.WriteLine($"  {r.Code,-6} {r.Name,-28} {r.Amount,12:0.00}");
                Console.WriteLine($"  {"Total expenses",-35} {st.TotalExpenses,12:0.00}");
                Console.WriteLine($"Net income: {st.NetIncome:0.00}");
                return 0;
            }
            case "balance-sheet":
            {
                var bs = Reports.BalanceSheet(book, OptDate(opts, "--as-of"));
                Console.WriteLine($"Balance Sheet — {book.Name} as of {bs.AsOf:yyyy-MM-dd}");
                Console.WriteLine("Assets");
                foreach (var r in bs.Assets) Console.WriteLine($"  {r.Code,-6} {r.Name,-28} {r.Amount,12:0.00}");
                Console.WriteLine($"  {"Total assets",-35} {bs.TotalAssets,12:0.00}");
                Console.WriteLine("Liabilities");
                foreach (var r in bs.Liabilities) Console.WriteLine($"  {r.Code,-6} {r.Name,-28} {r.Amount,12:0.00}");
                Console.WriteLine("Equity");
                foreach (var r in bs.Equity) Console.WriteLine($"  {r.Code,-6} {r.Name,-28} {r.Amount,12:0.00}");
                Console.WriteLine($"  {"Net income (retained)",-35} {bs.NetIncome,12:0.00}");
                Console.WriteLine($"  {"Total L+E",-35} {bs.TotalLiabilitiesAndEquity,12:0.00}");
                Console.WriteLine(bs.Balanced ? "Balanced." : "OUT OF BALANCE — this should never happen.");
                return bs.Balanced ? 0 : 3;
            }
            default:
                Console.Error.WriteLine("usage: ledger report <trial-balance|income|balance-sheet> --file <book.json> ...");
                return 1;
        }
    }

    private static int LedgerCommand(string[] args)
    {
        var opts = Opts(args, 1);
        var file = Require(opts, "--file");
        var book = JsonBookStore.Load(file);
        var code = Require(opts, "--account");
        var ledger = Reports.AccountLedger(book, code, OptDate(opts, "--from"), OptDate(opts, "--to"));
        Console.WriteLine($"Ledger — {ledger.Account.Code} {ledger.Account.Name} ({ledger.Account.Type})");
        Console.WriteLine($"Opening balance: {ledger.OpeningBalance:0.00} (debit-positive)");
        Console.WriteLine($"{"Date",-11} {"Description",-30} {"Debit",12} {"Credit",12} {"Balance",12}");
        foreach (var r in ledger.Rows)
            Console.WriteLine($"{r.Date:yyyy-MM-dd}  {Truncate(r.Description, 28),-28} {r.Debit,12:0.00} {r.Credit,12:0.00} {r.RunningBalance,12:0.00}");
        Console.WriteLine($"Closing balance: {ledger.ClosingBalance:0.00}");
        return 0;
    }

    private static int ImportCommand(string[] args)
    {
        var opts = Opts(args, 1);
        var file = Require(opts, "--file");
        var book = JsonBookStore.Load(file);
        var result = CsvImporter.Import(book, Require(opts, "--csv"));
        JsonBookStore.Save(book, file);
        Console.WriteLine($"Imported {result.EntriesPosted} entries.");
        foreach (var error in result.Errors)
            Console.Error.WriteLine($"  skipped: {error}");
        return result.Errors.Count == 0 ? 0 : 2;
    }

    // ---------- helpers ----------

    private static Dictionary<string, string> Opts(string[] args, int start)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = start; i < args.Length - 1; i++)
            if (args[i].StartsWith("--", StringComparison.Ordinal))
                map[args[i]] = args[i + 1];
        return map;
    }

    private static IEnumerable<string> OptsMulti(string[] args, string name)
    {
        for (var i = 0; i < args.Length - 1; i++)
            if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase))
                yield return args[i + 1];
    }

    private static string Require(Dictionary<string, string> opts, string name) =>
        opts.TryGetValue(name, out var value) ? value : throw new LedgerException($"Missing required option {name}.");

    private static DateOnly ParseDate(string value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d : throw new LedgerException($"Date '{value}' is not yyyy-MM-dd.");

    private static DateOnly? OptDate(Dictionary<string, string> opts, string name) =>
        opts.TryGetValue(name, out var value) ? ParseDate(value) : null;

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..(max - 1)] + "…";

    private static int Unknown(string command)
    {
        Console.Error.WriteLine($"Unknown command '{command}'.");
        PrintUsage();
        return 1;
    }

    private static void PrintUsage()
    {
        Console.WriteLine("""
            ledger — double-entry bookkeeping from the terminal.

              ledger init --file <book.json> [--name NAME] [--currency USD]
              ledger account add --file <book.json> --code 1000 --name Cash --type Asset [--parent 1000]
              ledger account list --file <book.json>
              ledger entry add --file <book.json> --date 2026-12-07 --desc "..." --line 1000:Dr:5000 --line 3000:Cr:5000
              ledger entry list --file <book.json>
              ledger entry reverse --file <book.json> --id <guid> --date 2026-12-08
              ledger report trial-balance --file <book.json> [--as-of 2026-12-31]
              ledger report income --file <book.json> --from 2026-01-01 --to 2026-12-31
              ledger report balance-sheet --file <book.json> [--as-of 2026-12-31]
              ledger ledger --file <book.json> --account 1000 [--from ...] [--to ...]
              ledger import --file <book.json> --csv entries.csv
            """);
    }
}
