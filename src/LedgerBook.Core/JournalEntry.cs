namespace LedgerBook.Core;

/// <summary>
/// A journal entry: a dated, described set of lines that must balance —
/// total debits equal total credits — or the entry is rejected outright.
/// Entries are immutable once posted; correcting one means posting a
/// reversing entry, never editing history.
/// </summary>
public sealed class JournalEntry
{
    public required Guid Id { get; init; }
    public required DateOnly Date { get; init; }
    public required string Description { get; init; }
    public required IReadOnlyList<EntryLine> Lines { get; init; }
    public string? Reference { get; init; }

    /// <summary>True once this entry has been reversed by a later entry.</summary>
    public bool IsReversed { get; set; }

    /// <summary>Id of the entry that reverses this one, if any.</summary>
    public Guid? ReversedBy { get; set; }

    /// <summary>Id of the entry this one reverses, if this is a reversal.</summary>
    public Guid? Reverses { get; set; }

    public decimal TotalDebits => Lines.Sum(l => l.Debit);
    public decimal TotalCredits => Lines.Sum(l => l.Credit);

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Description))
            throw new LedgerException("Journal entry must have a description.");
        if (Lines.Count < 2)
            throw new LedgerException("Journal entry needs at least two lines (a debit and a credit).");
        if (TotalDebits == 0)
            throw new LedgerException("Journal entry totals zero; nothing to post.");
        if (TotalDebits != TotalCredits)
            throw new LedgerException(
                $"Journal entry does not balance: debits {TotalDebits:0.00} != credits {TotalCredits:0.00}.");
        foreach (var line in Lines)
            line.Validate(currency: "");
    }
}
