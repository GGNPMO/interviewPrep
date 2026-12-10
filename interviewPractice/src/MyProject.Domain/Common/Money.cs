using System.Globalization;

namespace MyProject.Domain.Common;

/// <summary>
/// VALUE OBJECT: an amount of money in a currency, e.g. 5,000.00 INR.
/// Immutable, always valid (only created through <see cref="Of"/>), rounded to 2 decimals (paise),
/// and never negative in this model. Two Money values are equal when amount and currency are equal.
/// </summary>
/// <remarks>
/// Why not a plain decimal: a decimal doesn't know its currency, and the rounding and
/// "not negative" rules would otherwise be repeated in every class that handles money.
/// </remarks>
public sealed record Money : IComparable<Money>
{
    public const string DefaultCurrency = "INR";

    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }

    /// <summary>ISO 4217 code, e.g. "INR".</summary>
    public string Currency { get; }

    public bool IsZero => Amount == 0m;

    /// <exception cref="DomainException">Negative amount or invalid currency code.</exception>
    public static Money Of(decimal amount, string currency)
    {
        if (amount < 0m)
            throw new DomainException($"Money cannot be negative (was {amount}).");
        if (currency is not { Length: 3 } || !currency.All(char.IsAsciiLetterUpper))
            throw new DomainException($"'{currency}' is not a valid 3-letter currency code.");

        return new Money(Math.Round(amount, 2, MidpointRounding.AwayFromZero), currency);
    }

    public static Money Inr(decimal amount) => Of(amount, DefaultCurrency);

    public static Money Zero(string currency) => Of(0m, currency);

    public static Money operator +(Money left, Money right)
    {
        EnsureSameCurrency(left, right);
        return Of(left.Amount + right.Amount, left.Currency);
    }

    /// <exception cref="DomainException">The result would be negative.</exception>
    public static Money operator -(Money left, Money right)
    {
        EnsureSameCurrency(left, right);
        return Of(left.Amount - right.Amount, left.Currency);
    }

    public static Money operator *(Money money, int times) => Of(money.Amount * times, money.Currency);

    public static bool operator >(Money left, Money right) => left.CompareTo(right) > 0;
    public static bool operator <(Money left, Money right) => left.CompareTo(right) < 0;
    public static bool operator >=(Money left, Money right) => left.CompareTo(right) >= 0;
    public static bool operator <=(Money left, Money right) => left.CompareTo(right) <= 0;

    public static Money Min(Money left, Money right) => left <= right ? left : right;

    public int CompareTo(Money? other)
    {
        ArgumentNullException.ThrowIfNull(other);
        EnsureSameCurrency(this, other);
        return Amount.CompareTo(other.Amount);
    }

    /// <summary>Culture-independent text for logs and messages, e.g. "1250.50 INR".</summary>
    public override string ToString() => $"{Amount.ToString("0.00", CultureInfo.InvariantCulture)} {Currency}";

    private static void EnsureSameCurrency(Money left, Money right)
    {
        if (left.Currency != right.Currency)
            throw new DomainException($"Cannot combine {left.Currency} with {right.Currency}.");
    }
}
