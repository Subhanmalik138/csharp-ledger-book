using LedgerBook.Core;

namespace LedgerBook.Tests;

public sealed class ReportsTests
{
    [Fact]
    public void TrialBalance_Balances()
    {
        var book = SampleBook.Create();
        var tb = Reports.TrialBalance(book, new DateOnly(2026, 1, 31));

        Assert.True(tb.Balanced);
        Assert.Equal(13000m, tb.TotalDebits);
        Assert.Equal(13000m, tb.TotalCredits);
        Assert.Equal(6, tb.Rows.Count);
        var cash = tb.Rows.Single(r => r.Code == "1000");
        Assert.Equal(9000m, cash.Debit);
        Assert.Equal(0m, cash.Credit);
        var equity = tb.Rows.Single(r => r.Code == "3000");
        Assert.Equal(0m, equity.Debit);
        Assert.Equal(10000m, equity.Credit);
    }

    [Fact]
    public void TrialBalance_ExcludesZeroBalanceAccounts()
    {
        var book = SampleBook.Create();
        book.AddAccount(new Account { Code = "6000", Name = "Unused", Type = AccountType.Expense });
        var tb = Reports.TrialBalance(book, new DateOnly(2026, 1, 31));
        Assert.DoesNotContain(tb.Rows, r => r.Code == "6000");
    }

    [Fact]
    public void IncomeStatement_ComputesNetIncome()
    {
        var book = SampleBook.Create();
        var st = Reports.IncomeStatement(book, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31));

        Assert.Equal(3000m, st.TotalRevenue);
        Assert.Equal(500m, st.TotalExpenses);
        Assert.Equal(2500m, st.NetIncome);
        Assert.Single(st.Revenue);
        Assert.Equal("4000", st.Revenue[0].Code);
    }

    [Fact]
    public void IncomeStatement_RespectsDateRange()
    {
        var book = SampleBook.Create();
        // Before the sale (Jan 15) and rent (Jan 20): no revenue, no expense.
        var st = Reports.IncomeStatement(book, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 10));
        Assert.Equal(0m, st.TotalRevenue);
        Assert.Equal(0m, st.NetIncome);
    }

    [Fact]
    public void BalanceSheet_Balances()
    {
        var book = SampleBook.Create();
        var bs = Reports.BalanceSheet(book, new DateOnly(2026, 1, 31));

        Assert.True(bs.Balanced);
        Assert.Equal(12500m, bs.TotalAssets); // 9000 cash + 1500 receivable + 2000 equipment
        Assert.Equal(12500m, bs.TotalLiabilitiesAndEquity); // 10000 equity + 2500 net income
        Assert.Equal(2500m, bs.NetIncome);
        Assert.Empty(bs.Liabilities);
    }

    [Fact]
    public void AccountLedger_RunningBalanceAndOpening()
    {
        var book = SampleBook.Create();
        var ledger = Reports.AccountLedger(book, "1000", new DateOnly(2026, 1, 10), new DateOnly(2026, 1, 31));

        Assert.Equal(10000m, ledger.OpeningBalance); // owner investment on Jan 5
        Assert.Equal(3, ledger.Rows.Count); // Jan 10 equipment, Jan 20 rent, Jan 25 collection
        Assert.Equal(8000m, ledger.Rows[0].RunningBalance); // -2000 equipment
        Assert.Equal(7500m, ledger.Rows[1].RunningBalance); // -500 rent
        Assert.Equal(9000m, ledger.Rows[2].RunningBalance); // +1500 collection
        Assert.Equal(9000m, ledger.ClosingBalance);
    }

    [Fact]
    public void AccountLedger_UnknownAccount_Throws()
    {
        var book = SampleBook.Create();
        Assert.Throws<LedgerException>(() => Reports.AccountLedger(book, "9999"));
    }
}
