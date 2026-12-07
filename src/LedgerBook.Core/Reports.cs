namespace LedgerBook.Core;

public sealed record TrialBalanceRow(string Code, string Name, AccountType Type, decimal Debit, decimal Credit);

public sealed record TrialBalance(DateOnly AsOf, IReadOnlyList<TrialBalanceRow> Rows, decimal TotalDebits, decimal TotalCredits)
{
    public bool Balanced => TotalDebits == TotalCredits;
}

public sealed record IncomeStatement(
    DateOnly From, DateOnly To,
    IReadOnlyList<(string Code, string Name, decimal Amount)> Revenue,
    IReadOnlyList<(string Code, string Name, decimal Amount)> Expenses,
    decimal TotalRevenue, decimal TotalExpenses, decimal NetIncome);

public sealed record BalanceSheet(
    DateOnly AsOf,
    IReadOnlyList<(string Code, string Name, decimal Amount)> Assets,
    IReadOnlyList<(string Code, string Name, decimal Amount)> Liabilities,
    IReadOnlyList<(string Code, string Name, decimal Amount)> Equity,
    decimal NetIncome,
    decimal TotalAssets, decimal TotalLiabilitiesAndEquity)
{
    public bool Balanced => TotalAssets == TotalLiabilitiesAndEquity;
}

public sealed record AccountLedgerRow(DateOnly Date, string Description, decimal Debit, decimal Credit, decimal RunningBalance);

public sealed record AccountLedger(
    Account Account, DateOnly? From, DateOnly? To,
    decimal OpeningBalance, IReadOnlyList<AccountLedgerRow> Rows, decimal ClosingBalance);

/// <summary>
/// Financial reports, computed purely from posted entries. Every report is a
/// pure function of the book — no caching, no stored totals — so a report can
/// never disagree with the underlying entries.
/// </summary>
public static class Reports
{
    /// <summary>
    /// Trial balance as of a date: every account with a non-zero balance,
    /// split into debit and credit columns. The two totals must be equal —
    /// that equality is the whole point of double-entry.
    /// </summary>
    public static TrialBalance TrialBalance(Book book, DateOnly? asOf = null)
    {
        var date = asOf ?? DateOnly.FromDateTime(DateTime.Today);
        var rows = new List<TrialBalanceRow>();
        foreach (var account in book.Accounts.OrderBy(a => a.Code))
        {
            var net = book.AccountBalance(account.Code, date); // debits - credits
            if (net == 0) continue;
            rows.Add(net > 0
                ? new TrialBalanceRow(account.Code, account.Name, account.Type, net, 0m)
                : new TrialBalanceRow(account.Code, account.Name, account.Type, 0m, -net));
        }
        return new TrialBalance(date, rows, rows.Sum(r => r.Debit), rows.Sum(r => r.Credit));
    }

    /// <summary>
    /// Income statement for a period: revenue (credit balances of revenue
    /// accounts) minus expenses (debit balances of expense accounts).
    /// </summary>
    public static IncomeStatement IncomeStatement(Book book, DateOnly from, DateOnly to)
    {
        var revenue = SumByAccount(book, AccountType.Revenue, from, to, creditPositive: true);
        var expenses = SumByAccount(book, AccountType.Expense, from, to, creditPositive: false);
        var totalRevenue = revenue.Sum(r => r.Amount);
        var totalExpenses = expenses.Sum(r => r.Amount);
        return new IncomeStatement(from, to, revenue, expenses, totalRevenue, totalExpenses, totalRevenue - totalExpenses);
    }

    /// <summary>
    /// Balance sheet as of a date: assets = liabilities + equity + net income.
    /// Net income is folded into equity (retained earnings), which is what
    /// makes the sheet balance.
    /// </summary>
    public static BalanceSheet BalanceSheet(Book book, DateOnly? asOf = null)
    {
        var date = asOf ?? DateOnly.FromDateTime(DateTime.Today);
        var assets = SumByAccount(book, AccountType.Asset, null, date, creditPositive: false);
        var liabilities = SumByAccount(book, AccountType.Liability, null, date, creditPositive: true);
        var equity = SumByAccount(book, AccountType.Equity, null, date, creditPositive: true);
        var netIncome = NetIncomeUpTo(book, date);
        var totalAssets = assets.Sum(a => a.Amount);
        var totalLAndE = liabilities.Sum(a => a.Amount) + equity.Sum(a => a.Amount) + netIncome;
        return new BalanceSheet(date, assets, liabilities, equity, netIncome, totalAssets, totalLAndE);
    }

    /// <summary>
    /// The running ledger of one account: opening balance, then every line in
    /// date order with a running balance (debit-positive convention).
    /// </summary>
    public static AccountLedger AccountLedger(Book book, string code, DateOnly? from = null, DateOnly? to = null)
    {
        var account = book.GetAccount(code);
        var opening = from is null
            ? 0m
            : book.Entries
                .Where(e => e.Date < from.Value)
                .SelectMany(e => e.Lines)
                .Where(l => l.AccountCode == code)
                .Sum(l => l.Debit - l.Credit);

        var running = opening;
        var rows = new List<AccountLedgerRow>();
        foreach (var entry in book.EntriesForAccount(code, from, to))
        {
            foreach (var line in entry.Lines.Where(l => l.AccountCode == code))
            {
                running += line.Debit - line.Credit;
                rows.Add(new AccountLedgerRow(entry.Date, entry.Description, line.Debit, line.Credit, running));
            }
        }
        return new AccountLedger(account, from, to, opening, rows, running);
    }

    private static decimal NetIncomeUpTo(Book book, DateOnly date)
    {
        var revenue = SumByAccount(book, AccountType.Revenue, null, date, creditPositive: true).Sum(r => r.Amount);
        var expenses = SumByAccount(book, AccountType.Expense, null, date, creditPositive: false).Sum(r => r.Amount);
        return revenue - expenses;
    }

    /// <summary>Sums balances of accounts of one type over a date range.</summary>
    private static List<(string Code, string Name, decimal Amount)> SumByAccount(
        Book book, AccountType type, DateOnly? from, DateOnly? to, bool creditPositive)
    {
        var result = new List<(string, string, decimal)>();
        foreach (var account in book.Accounts.Where(a => a.Type == type).OrderBy(a => a.Code))
        {
            var balance = BalanceInRange(book, account.Code, from, to); // debits - credits
            var amount = creditPositive ? -balance : balance;
            if (amount != 0)
                result.Add((account.Code, account.Name, amount));
        }
        return result;
    }

    private static decimal BalanceInRange(Book book, string code, DateOnly? from, DateOnly? to) =>
        book.Entries
            .Where(e => (from is null || e.Date >= from.Value) && (to is null || e.Date <= to.Value))
            .SelectMany(e => e.Lines)
            .Where(l => l.AccountCode == code)
            .Sum(l => l.Debit - l.Credit);
}
