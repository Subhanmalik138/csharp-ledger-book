namespace LedgerBook.Core;

/// <summary>
/// A single account in the chart of accounts. Accounts are identified by a
/// short code (conventionally grouped by type: 1xxx assets, 2xxx liabilities,
/// 3xxx equity, 4xxx revenue, 5xxx expenses) and may form a hierarchy through
/// <see cref="ParentCode"/> — e.g. "1010 Cash" under "1000 Current Assets".
/// </summary>
public sealed class Account
{
    public required string Code { get; init; }
    public required string Name { get; init; }
    public required AccountType Type { get; init; }
    public string? ParentCode { get; init; }
    public string? Description { get; init; }
    public bool IsActive { get; set; } = true;

    /// <summary>Normal balance side, derived from the account type.</summary>
    public bool IsDebitNormal => Type.IsDebitNormal();

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Code))
            throw new LedgerException("Account code must not be empty.");
        if (Code.Any(char.IsWhiteSpace))
            throw new LedgerException($"Account code '{Code}' must not contain whitespace.");
        if (string.IsNullOrWhiteSpace(Name))
            throw new LedgerException($"Account '{Code}' must have a name.");
        if (ParentCode == Code)
            throw new LedgerException($"Account '{Code}' cannot be its own parent.");
    }
}
