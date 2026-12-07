namespace LedgerBook.Core;

/// <summary>
/// A book: one business's chart of accounts plus its posted journal entries.
/// The book is the consistency boundary — every rule (balanced entries,
/// known active accounts, unique codes, immutable history) is enforced here,
/// so anything that reaches the store is already valid.
/// </summary>
public sealed class Book
{
    public required string Name { get; init; }
    public required string Currency { get; init; }
    public List<Account> Accounts { get; init; } = new();
    public List<JournalEntry> Entries { get; init; } = new();

    public Account GetAccount(string code) =>
        Accounts.FirstOrDefault(a => a.Code == code)
        ?? throw new LedgerException($"No account with code '{code}'.");

    public bool HasAccount(string code) => Accounts.Any(a => a.Code == code);

    public Account AddAccount(Account account)
    {
        account.Validate();
        if (HasAccount(account.Code))
            throw new LedgerException($"Account code '{account.Code}' already exists.");
        if (account.ParentCode is not null && !HasAccount(account.ParentCode))
            throw new LedgerException($"Parent account '{account.ParentCode}' does not exist.");
        Accounts.Add(account);
        return account;
    }

    /// <summary>
    /// Posts a journal entry after validating it and every line against the
    /// chart of accounts. Throws <see cref="LedgerException"/> on any rule
    /// violation; nothing is stored in that case.
    /// </summary>
    public JournalEntry PostEntry(JournalEntry entry)
    {
        entry.Validate();
        if (Entries.Any(e => e.Id == entry.Id))
            throw new LedgerException($"An entry with id {entry.Id} is already posted.");
        foreach (var line in entry.Lines)
        {
            var account = GetAccount(line.AccountCode);
            if (!account.IsActive)
                throw new LedgerException($"Account '{line.AccountCode}' is inactive; post to an active account.");
        }
        Entries.Add(entry);
        return entry;
    }

    /// <summary>
    /// Reverses a posted entry by posting an equal-and-opposite entry on the
    /// given date. The original is kept, marked reversed; history is never
    /// edited.
    /// </summary>
    public JournalEntry ReverseEntry(Guid entryId, DateOnly date, string? description = null)
    {
        var original = Entries.FirstOrDefault(e => e.Id == entryId)
            ?? throw new LedgerException($"No posted entry with id {entryId}.");
        if (original.IsReversed)
            throw new LedgerException($"Entry {entryId} has already been reversed.");

        var reversal = new JournalEntry
        {
            Id = Guid.NewGuid(),
            Date = date,
            Description = description ?? $"Reversal of: {original.Description}",
            Reference = original.Reference,
            Reverses = original.Id,
            Lines = original.Lines
                .Select(l => new EntryLine { AccountCode = l.AccountCode, Debit = l.Credit, Credit = l.Debit })
                .ToList()
        };
        PostEntry(reversal);
        original.IsReversed = true;
        original.ReversedBy = reversal.Id;
        return reversal;
    }

    /// <summary>
    /// Net balance of an account: total debits minus total credits.
    /// Positive means a debit balance, negative a credit balance.
    /// </summary>
    public decimal AccountBalance(string code, DateOnly? upTo = null)
    {
        _ = GetAccount(code); // throws on unknown code
        var lines = Entries
            .Where(e => upTo is null || e.Date <= upTo.Value)
            .SelectMany(e => e.Lines)
            .Where(l => l.AccountCode == code);
        return lines.Sum(l => l.Debit - l.Credit);
    }

    /// <summary>Entries touching an account, in date order, optionally bounded by dates.</summary>
    public IReadOnlyList<JournalEntry> EntriesForAccount(
        string code, DateOnly? from = null, DateOnly? to = null)
    {
        _ = GetAccount(code);
        return Entries
            .Where(e => (from is null || e.Date >= from.Value)
                     && (to is null || e.Date <= to.Value)
                     && e.Lines.Any(l => l.AccountCode == code))
            .OrderBy(e => e.Date)
            .ThenBy(e => e.Id)
            .ToList();
    }
}
