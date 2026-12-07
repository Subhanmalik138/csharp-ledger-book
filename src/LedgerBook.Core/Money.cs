namespace LedgerBook.Core;

/// <summary>
/// Money in the book's single currency. All arithmetic goes through
/// <see cref="decimal"/> — never binary floating point — and amounts are
/// rounded to two decimal places (half away from zero) at the boundary,
/// so a cent can never be created or lost by rounding drift.
/// </summary>
public readonly record struct Money(decimal Amount, string Currency)
{
    public static Money Zero(string currency) => new(0m, currency);

    public static Money Of(decimal amount, string currency)
    {
        if (amount < 0)
            throw new LedgerException("Money amounts must not be negative.");
        if (string.IsNullOrWhiteSpace(currency))
            throw new LedgerException("Money requires a currency code.");
        return new Money(decimal.Round(amount, 2, MidpointRounding.AwayFromZero), currency.Trim().ToUpperInvariant());
    }

    public Money Add(Money other)
    {
        RequireSameCurrency(other);
        return new Money(Amount + other.Amount, Currency);
    }

    public Money Subtract(Money other)
    {
        RequireSameCurrency(other);
        return new Money(Amount - other.Amount, Currency);
    }

    public Money Negate() => new(-Amount, Currency);

    public bool IsZero => Amount == 0m;

    private void RequireSameCurrency(Money other)
    {
        if (!string.Equals(Currency, other.Currency, StringComparison.OrdinalIgnoreCase))
            throw new LedgerException($"Cannot combine {Currency} with {other.Currency}: the book is single-currency.");
    }
}
