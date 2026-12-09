using Microfinance.Domain.Common;

namespace Microfinance.Domain.Loans;

/// <summary>
/// One scheduled repayment of a loan, e.g. "installment 3: 1,050.00 INR due on 2027-03-15".
/// </summary>
/// <remarks>
/// <para>An ENTITY that lives INSIDE the <see cref="Loan"/> aggregate. Its identity is local: "installment
/// number 3 of this loan". Nobody outside the loan can change it: the methods that modify it are
/// <c>internal</c>, and the loan decides when to call them. That's how the aggregate protects its rules.</para>
/// </remarks>
public sealed class Installment
{
    internal Installment(int number, DateOnly dueDate, Money amountDue)
    {
        Number = number;
        DueDate = dueDate;
        AmountDue = amountDue;
        AmountPaid = Money.Zero(amountDue.Currency);
    }

    /// <summary>1, 2, 3, … in due-date order.</summary>
    public int Number { get; }

    public DateOnly DueDate { get; }

    public Money AmountDue { get; }

    public Money AmountPaid { get; private set; }

    /// <summary>The date the installment became fully paid; null while not fully paid.</summary>
    public DateOnly? PaidOn { get; private set; }

    public Money Remaining => AmountDue - AmountPaid;

    public bool IsPaid => AmountPaid == AmountDue;

    /// <summary>True if not fully paid and the due date has passed.</summary>
    public bool IsOverdueOn(DateOnly date) => !IsPaid && DueDate < date;

    /// <summary>Applies as much of <paramref name="available"/> as this installment needs.</summary>
    /// <returns>What is left over for the next installment.</returns>
    internal Money ApplyPayment(Money available, DateOnly paidOn)
    {
        var applied = Money.Min(available, Remaining);
        AmountPaid += applied;
        if (IsPaid) PaidOn = paidOn;
        return available - applied;
    }
}
