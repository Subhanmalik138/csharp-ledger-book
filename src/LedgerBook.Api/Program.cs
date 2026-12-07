using System.Globalization;
using LedgerBook.Core;

var file = ArgValue(args, "--file") ?? "ledger.json";
var book = File.Exists(file) ? JsonBookStore.Load(file) : JsonBookStore.CreateNew("LedgerBook", "USD", file);
var gate = new object();

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

static IResult LedgerError(LedgerException ex) => Results.BadRequest(new { error = ex.Message });
static DateOnly? ParseDate(string? value) =>
    value is null ? null
    : DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
        ? d : throw new LedgerException($"Date '{value}' is not yyyy-MM-dd.");

app.MapGet("/", () => new { name = book.Name, currency = book.Currency, accounts = book.Accounts.Count, entries = book.Entries.Count });

app.MapGet("/accounts", () =>
{
    lock (gate) return Results.Ok(book.Accounts.OrderBy(a => a.Code).ToList());
});

app.MapPost("/accounts", (AccountDto dto) =>
{
    try
    {
        lock (gate)
        {
            if (!Enum.TryParse<AccountType>(dto.Type, ignoreCase: true, out var type))
                throw new LedgerException($"Unknown account type '{dto.Type}'. Use Asset, Liability, Equity, Revenue or Expense.");
            var account = book.AddAccount(new Account
            {
                Code = dto.Code, Name = dto.Name, Type = type,
                ParentCode = dto.ParentCode, Description = dto.Description
            });
            JsonBookStore.Save(book, file);
            return Results.Created($"/accounts/{account.Code}", account);
        }
    }
    catch (LedgerException ex) { return LedgerError(ex); }
});

app.MapGet("/entries", (string? account) =>
{
    lock (gate)
    {
        var entries = book.Entries.AsEnumerable();
        if (account is not null)
            entries = entries.Where(e => e.Lines.Any(l => l.AccountCode == account));
        return Results.Ok(entries.OrderBy(e => e.Date).ToList());
    }
});

app.MapPost("/entries", (EntryDto dto) =>
{
    try
    {
        lock (gate)
        {
            var entry = book.PostEntry(new JournalEntry
            {
                Id = Guid.NewGuid(),
                Date = dto.Date,
                Description = dto.Description,
                Reference = dto.Reference,
                Lines = dto.Lines.Select(l => new EntryLine
                {
                    AccountCode = l.AccountCode, Debit = l.Debit, Credit = l.Credit
                }).ToList()
            });
            JsonBookStore.Save(book, file);
            return Results.Created($"/entries/{entry.Id}", entry);
        }
    }
    catch (LedgerException ex) { return LedgerError(ex); }
});

app.MapPost("/entries/{id:guid}/reverse", (Guid id, ReverseDto dto) =>
{
    try
    {
        lock (gate)
        {
            var reversal = book.ReverseEntry(id, dto.Date, dto.Description);
            JsonBookStore.Save(book, file);
            return Results.Created($"/entries/{reversal.Id}", reversal);
        }
    }
    catch (LedgerException ex) { return LedgerError(ex); }
});

app.MapGet("/reports/trial-balance", (string? asOf) =>
{
    try
    {
        lock (gate) return Results.Ok(Reports.TrialBalance(book, ParseDate(asOf)));
    }
    catch (LedgerException ex) { return LedgerError(ex); }
});

app.MapGet("/reports/income-statement", (string? from, string? to) =>
{
    try
    {
        if (from is null || to is null)
            throw new LedgerException("Income statement needs ?from=yyyy-MM-dd&to=yyyy-MM-dd.");
        lock (gate) return Results.Ok(Reports.IncomeStatement(book, ParseDate(from)!.Value, ParseDate(to)!.Value));
    }
    catch (LedgerException ex) { return LedgerError(ex); }
});

app.MapGet("/reports/balance-sheet", (string? asOf) =>
{
    try
    {
        lock (gate) return Results.Ok(Reports.BalanceSheet(book, ParseDate(asOf)));
    }
    catch (LedgerException ex) { return LedgerError(ex); }
});

app.MapGet("/accounts/{code}/ledger", (string code, string? from, string? to) =>
{
    try
    {
        lock (gate) return Results.Ok(Reports.AccountLedger(book, code, ParseDate(from), ParseDate(to)));
    }
    catch (LedgerException ex) { return LedgerError(ex); }
});

app.Run();

static string? ArgValue(string[] args, string name)
{
    for (var i = 0; i < args.Length - 1; i++)
        if (args[i] == name)
            return args[i + 1];
    return null;
}

public sealed record AccountDto(string Code, string Name, string Type, string? ParentCode, string? Description);
public sealed record LineDto(string AccountCode, decimal Debit, decimal Credit);
public sealed record EntryDto(DateOnly Date, string Description, string? Reference, List<LineDto> Lines);
public sealed record ReverseDto(DateOnly Date, string? Description);
