using LedgerBook.Core;

namespace LedgerBook.Tests;

public sealed class BookTests
{
    [Fact]
    public void PostBalancedEntry_StoresIt()
    {
        var book = SampleBook.Create();
        Assert.Equal(5, book.Entries.Count);
        Assert.Equal(9000m, book.AccountBalance("1000")); // cash
        Assert.Equal(1500m, book.AccountBalance("1100")); // receivable
        Assert.Equal(2000m, book.AccountBalance("1500")); // equipment
        Assert.Equal(-10000m, book.AccountBalance("3000")); // equity (credit)
        Assert.Equal(-3000m, book.AccountBalance("4000")); // revenue (credit)
        Assert.Equal(500m, book.AccountBalance("5000")); // rent
    }

    [Fact]
    public void PostUnbalancedEntry_IsRejected()
    {
        var book = SampleBook.Create();
        var ex = Assert.Throws<LedgerException>(() =>
            SampleBook.Post(book, "2026-02-01", "Unbalanced",
                ("1000", 100m, 0m), ("4000", 0m, 90m)));
        Assert.Contains("does not balance", ex.Message);
        Assert.Equal(5, book.Entries.Count); // nothing stored
    }

    [Fact]
    public void PostSingleLineEntry_IsRejected()
    {
        var book = SampleBook.Create();
        Assert.Throws<LedgerException>(() =>
            book.PostEntry(new JournalEntry
            {
                Id = Guid.NewGuid(),
                Date = new DateOnly(2026, 2, 1),
                Description = "One line",
                Lines = [new EntryLine { AccountCode = "1000", Debit = 100m, Credit = 0m }]
            }));
    }

    [Fact]
    public void PostEntryToUnknownAccount_IsRejected()
    {
        var book = SampleBook.Create();
        var ex = Assert.Throws<LedgerException>(() =>
            SampleBook.Post(book, "2026-02-01", "Ghost account",
                ("9999", 100m, 0m), ("4000", 0m, 100m)));
        Assert.Contains("9999", ex.Message);
    }

    [Fact]
    public void PostEntryToInactiveAccount_IsRejected()
    {
        var book = SampleBook.Create();
        book.GetAccount("5000").IsActive = false;
        Assert.Throws<LedgerException>(() =>
            SampleBook.Post(book, "2026-02-01", "Rent again",
                ("5000", 100m, 0m), ("1000", 0m, 100m)));
    }

    [Fact]
    public void PostEntryWithBothSidesOnOneLine_IsRejected()
    {
        var book = SampleBook.Create();
        Assert.Throws<LedgerException>(() =>
            book.PostEntry(new JournalEntry
            {
                Id = Guid.NewGuid(),
                Date = new DateOnly(2026, 2, 1),
                Description = "Both sides",
                Lines =
                [
                    new EntryLine { AccountCode = "1000", Debit = 50m, Credit = 50m },
                    new EntryLine { AccountCode = "4000", Debit = 0m, Credit = 100m }
                ]
            }));
    }

    [Fact]
    public void PostDuplicateEntryId_IsRejected()
    {
        var book = SampleBook.Create();
        var id = Guid.NewGuid();
        var entry = new JournalEntry
        {
            Id = id,
            Date = new DateOnly(2026, 2, 1),
            Description = "First",
            Lines =
            [
                new EntryLine { AccountCode = "1000", Debit = 10m, Credit = 0m },
                new EntryLine { AccountCode = "4000", Debit = 0m, Credit = 10m }
            ]
        };
        book.PostEntry(entry);
        Assert.Throws<LedgerException>(() => book.PostEntry(entry));
    }

    [Fact]
    public void AddDuplicateAccountCode_IsRejected()
    {
        var book = SampleBook.Create();
        Assert.Throws<LedgerException>(() =>
            book.AddAccount(new Account { Code = "1000", Name = "Cash again", Type = AccountType.Asset }));
    }

    [Fact]
    public void AddAccountWithMissingParent_IsRejected()
    {
        var book = SampleBook.Create();
        Assert.Throws<LedgerException>(() =>
            book.AddAccount(new Account { Code = "1010", Name = "Petty Cash", Type = AccountType.Asset, ParentCode = "1999" }));
    }

    [Fact]
    public void AddAccountWithOwnCodeAsParent_IsRejected()
    {
        var book = new Book { Name = "T", Currency = "USD" };
        Assert.Throws<LedgerException>(() =>
            book.AddAccount(new Account { Code = "1000", Name = "Cash", Type = AccountType.Asset, ParentCode = "1000" }));
    }

    [Fact]
    public void ReverseEntry_PostsOppositeAndMarksOriginal()
    {
        var book = SampleBook.Create();
        var original = book.Entries[3]; // rent payment of 500
        var reversal = book.ReverseEntry(original.Id, new DateOnly(2026, 2, 1));

        Assert.True(original.IsReversed);
        Assert.Equal(reversal.Id, original.ReversedBy);
        Assert.Equal(original.Id, reversal.Reverses);
        Assert.Equal(0m, book.AccountBalance("5000")); // rent undone
        Assert.Equal(9500m, book.AccountBalance("1000")); // cash back
        Assert.Equal(6, book.Entries.Count);
    }

    [Fact]
    public void ReverseAlreadyReversedEntry_IsRejected()
    {
        var book = SampleBook.Create();
        var original = book.Entries[0];
        book.ReverseEntry(original.Id, new DateOnly(2026, 2, 1));
        Assert.Throws<LedgerException>(() => book.ReverseEntry(original.Id, new DateOnly(2026, 2, 2)));
    }

    [Fact]
    public void ReverseUnknownEntry_IsRejected()
    {
        var book = SampleBook.Create();
        Assert.Throws<LedgerException>(() => book.ReverseEntry(Guid.NewGuid(), new DateOnly(2026, 2, 1)));
    }

    [Fact]
    public void AccountBalance_RespectsAsOfDate()
    {
        var book = SampleBook.Create();
        // Cash before the 2026-01-25 collection: 10000 - 2000 - 500 = 7500.
        Assert.Equal(7500m, book.AccountBalance("1000", new DateOnly(2026, 1, 20)));
        Assert.Equal(9000m, book.AccountBalance("1000", new DateOnly(2026, 1, 31)));
    }

    [Fact]
    public void Money_RoundsToCentsAndRejectsNegatives()
    {
        Assert.Equal(10.01m, Money.Of(10.005m, "usd").Amount); // half away from zero
        Assert.Equal("USD", Money.Of(1m, "usd").Currency);
        Assert.Throws<LedgerException>(() => Money.Of(-1m, "USD"));
        Assert.Throws<LedgerException>(() => Money.Of(1m, "USD").Add(Money.Of(1m, "EUR")));
    }
}
