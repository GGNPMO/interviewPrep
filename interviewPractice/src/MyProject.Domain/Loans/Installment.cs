using MyProject.Domain.Common;

namespace MyProject.Domain.Loans;

/// <summary>
/// CHILD ENTITY of the <see cref="Loan"/> aggregate: one scheduled repayment.
/// Only the loan can change it (the changing method is <c>internal</c>).
/// </summary>
/// <remarks>
/// The due amount is split into principal and interest, because accounting must book them to different
/// ledgers (principal reduces the loan asset; interest is income).
/// </remarks>
public sealed class Installment
{
    internal Installment(int number, DateOnly dueDate, Money principalDue, Money interestDue)
    {
        Number = number;
        DueDate = dueDate;
        PrincipalDue = principalDue;
        InterestDue = interestDue;
        AmountPaid = Money.Zero(principalDue.Currency);
    }

    public int Id { get; private set; }

    /// <summary>1, 2, 3, … in due-date order.</summary>
    public int Number { get; private set; }

    public DateOnly DueDate { get; private set; }

    public Money PrincipalDue { get; private set; }

    public Money InterestDue { get; private set; }

    public Money AmountDue => PrincipalDue + InterestDue;

    public Money AmountPaid { get; private set; }

    /// <summary>The date the installment became fully paid.</summary>
    public DateOnly? PaidOn { get; private set; }

    public Money Remaining => AmountDue - AmountPaid;

    public bool IsPaid => AmountPaid >= AmountDue;

    public bool IsOverdueOn(DateOnly date) => !IsPaid && DueDate < date;

    /// <summary>Applies as much of <paramref name="available"/> as needed and returns what is left.</summary>
    internal Money ApplyPayment(Money available, DateOnly paidOn)
    {
        var applied = Money.Min(available, Remaining);
        AmountPaid += applied;
        if (IsPaid) PaidOn = paidOn;
        return available - applied;
    }
}
