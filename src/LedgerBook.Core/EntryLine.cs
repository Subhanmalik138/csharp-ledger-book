namespace LedgerBook.Core;

/// <summary>
/// One line of a journal entry: a debit or a credit against a single account.
/// Exactly one of <see cref="Debit"/> / <see cref="Credit"/> must be positive;
/// the other must be zero. A line never carries both sides.
/// </summary>
public sealed class EntryLine
{
    public required string AccountCode { get; init; }
    public decimal Debit { get; init; }
    public decimal Credit { get; init; }

    public void Validate(string currency)
    {
        if (string.IsNullOrWhiteSpace(AccountCode))
            throw new LedgerException("Entry line must name an account.");
        if (Debit < 0 || Credit < 0)
            throw new LedgerException($"Line for account '{AccountCode}' has a negative amount.");
        if (Debit > 0 && Credit > 0)
            throw new LedgerException($"Line for account '{AccountCode}' has both a debit and a credit; a line carries one side only.");
        if (Debit == 0 && Credit == 0)
            throw new LedgerException($"Line for account '{AccountCode}' is zero on both sides.");
        if (decimal.Round(Debit, 2) != Debit || decimal.Round(Credit, 2) != Credit)
            throw new LedgerException($"Line for account '{AccountCode}' has more than two decimal places.");
        _ = currency; // currency is enforced at the book level; kept for future multi-currency books.
    }
}
