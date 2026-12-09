using System.Globalization;

namespace Microfinance.Domain.Common;

/// <summary>
/// VALUE OBJECT: an amount of money in a currency, e.g. 5,000.00 INR.
/// </summary>
/// <remarks>
/// <para><b>Why not just a <c>decimal</c>?</b> ("primitive obsession")</para>
/// <list type="bullet">
/// <item>A decimal doesn't know its currency, so 100 USD + 100 INR would silently give 200.</item>
/// <item>Rules (not negative, 2 decimal places, same-currency maths) would be repeated everywhere.</item>
/// <item>Method signatures become self-explaining: <c>Disburse(Money amount)</c> vs <c>Disburse(decimal x)</c>.</item>
/// </list>
/// <para><b>Value object rules:</b> immutable (every operation returns a NEW Money), equal when the values
/// are equal (a <c>record</c> gives us that), and always valid (it can only be created through <see cref="Of"/>).</para>
/// <para><b>Business decisions encoded here</b> (in a real company, agreed with the finance team):
/// money is never negative in this model, and amounts are rounded to 2 decimals, midpoint away from zero.</para>
/// </remarks>
public sealed record Money : IComparable<Money>
{
    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }

    /// <summary>ISO 4217 code, e.g. "INR", "USD", "KES".</summary>
    public string Currency { get; }

    public bool IsZero => Amount == 0m;

    /// <summary>Creates a valid amount. This is the ONLY way to create Money.</summary>
    /// <exception cref="DomainException">Negative amount or invalid currency code.</exception>
    public static Money Of(decimal amount, string currency)
    {
        if (amount < 0m)
            throw new DomainException($"Money cannot be negative (was {amount}).");
        if (currency is not { Length: 3 } || !currency.All(char.IsAsciiLetterUpper))
            throw new DomainException($"'{currency}' is not a valid 3-letter currency code (e.g. INR).");

        return new Money(decimal.Round(amount, 2, MidpointRounding.AwayFromZero), currency);
    }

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

    /// <summary>Culture-independent text, e.g. "5000.00 INR" (for logs and messages, not for UI display).</summary>
    public override string ToString() => $"{Amount.ToString("0.00", CultureInfo.InvariantCulture)} {Currency}";

    private static void EnsureSameCurrency(Money left, Money right)
    {
        if (left.Currency != right.Currency)
            throw new DomainException($"Cannot combine {left.Currency} with {right.Currency}.");
    }
}
