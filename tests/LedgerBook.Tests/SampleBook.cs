using LedgerBook.Core;

namespace LedgerBook.Tests;

/// <summary>Shared fixture: a tiny business book with known numbers.</summary>
public static class SampleBook
{
    public static Book Create()
    {
        var book = new Book { Name = "Demo Co", Currency = "USD" };
        book.AddAccount(new Account { Code = "1000", Name = "Cash", Type = AccountType.Asset });
        book.AddAccount(new Account { Code = "1100", Name = "Accounts Receivable", Type = AccountType.Asset });
        book.AddAccount(new Account { Code = "1500", Name = "Equipment", Type = AccountType.Asset });
        book.AddAccount(new Account { Code = "3000", Name = "Owner's Equity", Type = AccountType.Equity });
        book.AddAccount(new Account { Code = "4000", Name = "Sales Revenue", Type = AccountType.Revenue });
        book.AddAccount(new Account { Code = "5000", Name = "Rent Expense", Type = AccountType.Expense });

        // Owner invests 10,000 cash.
        Post(book, "2026-01-05", "Owner investment",
            ("1000", 10000m, 0m), ("3000", 0m, 10000m));
        // Buy equipment for 2,000 cash.
        Post(book, "2026-01-10", "Buy equipment",
            ("1500", 2000m, 0m), ("1000", 0m, 2000m));
        // Sell 3,000 on credit.
        Post(book, "2026-01-15", "Sale on credit",
            ("1100", 3000m, 0m), ("4000", 0m, 3000m));
        // Pay 500 rent.
        Post(book, "2026-01-20", "Pay rent",
            ("5000", 500m, 0m), ("1000", 0m, 500m));
        // Collect 1,500 from customer.
        Post(book, "2026-01-25", "Collect receivable",
            ("1000", 1500m, 0m), ("1100", 0m, 1500m));
        return book;
    }

    public static JournalEntry Post(Book book, string date, string description, params (string Code, decimal Dr, decimal Cr)[] lines) =>
        book.PostEntry(new JournalEntry
        {
            Id = Guid.NewGuid(),
            Date = DateOnly.Parse(date),
            Description = description,
            Lines = lines.Select(l => new EntryLine { AccountCode = l.Code, Debit = l.Dr, Credit = l.Cr }).ToList()
        });
}
