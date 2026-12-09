using Microfinance.Domain.Borrowers;
using Microfinance.Domain.Common;

namespace Microfinance.Domain.Loans;

/// <summary>
/// AGGREGATE ROOT for a microfinance loan: application, approval, disbursement, repayment schedule
/// and repayments.
/// </summary>
/// <remarks>
/// <para><b>What "aggregate root" means:</b> the Loan and its <see cref="Installment"/>s form one unit
/// (the aggregate). Outside code may only talk to the Loan (the root), never change an installment
/// directly. So every business rule about loans is checked in ONE place, here, and the whole unit
/// is saved in one transaction.</para>
///
/// <para><b>Design decisions (each one is a lesson point):</b></para>
/// <list type="number">
/// <item><b>No public setters.</b> State changes only through business methods with business names
/// (<see cref="Approve"/>, <see cref="Disburse"/>, <see cref="RecordRepayment"/>), which check the rules.</item>
/// <item><b>Private constructor + static factory <see cref="Apply"/>.</b> A Loan can't exist in an invalid
/// state; and "Apply" is the word loan officers use (ubiquitous language), unlike "new Loan()".</item>
/// <item><b>Guarded state transitions.</b> You can't disburse a loan that wasn't approved, or repay a
/// rejected one. See <see cref="LoanStatus"/>.</item>
/// <item><b>Other aggregates are referenced by ID</b> (<see cref="BorrowerId"/>), not by object. The Borrower
/// is a separate aggregate with its own rules and its own transaction.</item>
/// <item><b>Dates are passed in</b>, never read from <c>DateTime.Now</c>, so rules are testable and
/// deterministic.</item>
/// <item><b>Collections are read-only from outside</b> (<see cref="Installments"/>).</item>
/// <item><b>No framework code</b> (no EF Core or JSON attributes). Persistence is lesson 07.</item>
/// </list>
///
/// <para><b>Simplifications for now</b> (later lessons improve them): flat interest only; no fees or
/// penalties; loan limits are constants (later: a LoanProduct); no domain events yet (lesson 03).</para>
/// </remarks>
public sealed class Loan : Entity<LoanId>
{
    public const int MinTermMonths = 1;
    public const int MaxTermMonths = 36;
    public const decimal MaxAnnualInterestRatePercent = 60m;

    private readonly List<Installment> _installments = [];

    private Loan(LoanId id, BorrowerId borrowerId, Money principal, decimal annualInterestRatePercent,
                 int termInMonths, DateOnly appliedOn)
        : base(id)
    {
        BorrowerId = borrowerId;
        Principal = principal;
        AnnualInterestRatePercent = annualInterestRatePercent;
        TermInMonths = termInMonths;
        AppliedOn = appliedOn;
        Status = LoanStatus.Applied;
    }

    public BorrowerId BorrowerId { get; }

    /// <summary>The amount lent to the borrower.</summary>
    public Money Principal { get; }

    /// <summary>Flat annual interest rate, e.g. 24 means 24% per year on the original principal.</summary>
    public decimal AnnualInterestRatePercent { get; }

    public int TermInMonths { get; }

    public DateOnly AppliedOn { get; }

    public LoanStatus Status { get; private set; }

    public DateOnly? DisbursedOn { get; private set; }

    public string? RejectionReason { get; private set; }

    /// <summary>The repayment schedule. Empty until the loan is disbursed.</summary>
    public IReadOnlyList<Installment> Installments => _installments.AsReadOnly();

    /// <summary>Principal + interest, i.e. the total the borrower must pay back. Zero before disbursement.</summary>
    public Money TotalRepayable => Sum(i => i.AmountDue);

    /// <summary>What the borrower still owes.</summary>
    public Money OutstandingBalance => Sum(i => i.Remaining);

    // ---------------------------------------------------------------------------------------------
    // Factory
    // ---------------------------------------------------------------------------------------------

    /// <summary>A borrower applies for a loan.</summary>
    /// <exception cref="DomainException">The amount, rate or term is outside the allowed limits.</exception>
    public static Loan Apply(BorrowerId borrowerId, Money principal, decimal annualInterestRatePercent,
                             int termInMonths, DateOnly appliedOn)
    {
        ArgumentNullException.ThrowIfNull(principal);

        if (borrowerId == default)
            throw new DomainException("A loan must belong to a borrower.");
        if (principal.IsZero)
            throw new DomainException("The loan amount must be greater than zero.");
        if (annualInterestRatePercent is < 0m or > MaxAnnualInterestRatePercent)
            throw new DomainException($"The interest rate must be between 0% and {MaxAnnualInterestRatePercent}% per year.");
        if (termInMonths is < MinTermMonths or > MaxTermMonths)
            throw new DomainException($"The term must be between {MinTermMonths} and {MaxTermMonths} months.");

        return new Loan(LoanId.New(), borrowerId, principal, annualInterestRatePercent, termInMonths, appliedOn);
    }

    // ---------------------------------------------------------------------------------------------
    // Behaviour (the business operations)
    // ---------------------------------------------------------------------------------------------

    /// <summary>A credit officer approves the application.</summary>
    public void Approve()
    {
        EnsureStatus(LoanStatus.Applied, "approve");
        Status = LoanStatus.Approved;
    }

    /// <summary>The application is rejected, with a reason that can be shown to the borrower.</summary>
    public void Reject(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("A rejection needs a reason.");
        EnsureStatus(LoanStatus.Applied, "reject");

        RejectionReason = reason.Trim();
        Status = LoanStatus.Rejected;
    }

    /// <summary>The money is paid out to the borrower; this creates the repayment schedule.</summary>
    public void Disburse(DateOnly disbursedOn)
    {
        EnsureStatus(LoanStatus.Approved, "disburse");
        if (disbursedOn < AppliedOn)
            throw new DomainException("A loan cannot be disbursed before the application date.");

        DisbursedOn = disbursedOn;
        BuildSchedule(disbursedOn);
        Status = LoanStatus.Disbursed;
    }

    /// <summary>
    /// Records money received from the borrower. It pays off installments oldest first; a payment can
    /// cover part of an installment or several installments. When everything is paid, the loan closes.
    /// </summary>
    public void RecordRepayment(Money amount, DateOnly paidOn)
    {
        ArgumentNullException.ThrowIfNull(amount);
        EnsureStatus(LoanStatus.Disbursed, "record a repayment for");

        if (amount.IsZero)
            throw new DomainException("A repayment must be greater than zero.");
        if (amount.Currency != Principal.Currency)
            throw new DomainException($"Repayments must be in {Principal.Currency}.");
        if (amount > OutstandingBalance)
            throw new DomainException($"The repayment ({amount}) is more than the outstanding balance ({OutstandingBalance}).");
        if (paidOn < DisbursedOn)
            throw new DomainException("A repayment cannot be dated before the disbursement.");

        var remaining = amount;
        foreach (var installment in _installments.Where(i => !i.IsPaid))
        {
            if (remaining.IsZero) break;
            remaining = installment.ApplyPayment(remaining, paidOn);
        }

        if (OutstandingBalance.IsZero)
            Status = LoanStatus.Closed;
    }

    /// <summary>Installments that should have been paid before <paramref name="asOf"/> but weren't.</summary>
    public IReadOnlyList<Installment> OverdueInstallments(DateOnly asOf) =>
        _installments.Where(i => i.IsOverdueOn(asOf)).ToList();

    // ---------------------------------------------------------------------------------------------
    // Private helpers
    // ---------------------------------------------------------------------------------------------

    /// <summary>
    /// FLAT interest (common in microfinance and easy to explain to borrowers):
    /// interest = principal × rate × years, spread evenly over the installments.
    /// Rounding: every installment is rounded to 2 decimals and the LAST one absorbs the difference,
    /// so the installments always add up exactly to the total.
    /// </summary>
    private void BuildSchedule(DateOnly firstMonthStart)
    {
        decimal totalInterest = Principal.Amount * (AnnualInterestRatePercent / 100m) * (TermInMonths / 12m);
        decimal total = decimal.Round(Principal.Amount + totalInterest, 2, MidpointRounding.AwayFromZero);
        decimal regular = decimal.Round(total / TermInMonths, 2, MidpointRounding.AwayFromZero);

        for (int n = 1; n <= TermInMonths; n++)
        {
            decimal amount = n < TermInMonths ? regular : total - regular * (TermInMonths - 1);
            _installments.Add(new Installment(n, firstMonthStart.AddMonths(n), Money.Of(amount, Principal.Currency)));
        }
    }

    private void EnsureStatus(LoanStatus required, string action)
    {
        if (Status != required)
            throw new DomainException($"Cannot {action} a loan that is {Status}; it must be {required}.");
    }

    private Money Sum(Func<Installment, Money> selector) =>
        _installments.Aggregate(Money.Zero(Principal.Currency), (total, i) => total + selector(i));
}
