namespace LedgerBook.Core;

/// <summary>Thrown when a bookkeeping rule is violated (unbalanced entry, unknown account, ...).</summary>
public sealed class LedgerException : Exception
{
    public LedgerException(string message) : base(message) { }
}
