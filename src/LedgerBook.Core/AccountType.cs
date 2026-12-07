namespace LedgerBook.Core;

/// <summary>
/// The five account types of double-entry bookkeeping. The type decides an
/// account's normal balance side: assets and expenses are debit-normal,
/// liabilities, equity and revenue are credit-normal.
/// </summary>
public enum AccountType
{
    Asset,
    Liability,
    Equity,
    Revenue,
    Expense
}

public static class AccountTypeExtensions
{
    public static bool IsDebitNormal(this AccountType type) =>
        type is AccountType.Asset or AccountType.Expense;
}
