using MyProject.Domain.Borrowers;
using MyProject.Domain.Branches;
using MyProject.Domain.Common;
using MyProject.Domain.Loans.Scheduling;
using MyProject.Domain.Products;
using MyProject.Domain.Staff;

namespace MyProject.Domain.Loans;

/// <summary>
/// AGGREGATE ROOT for a microfinance loan: application, approval (maker-checker), disbursement,
/// repayment schedule and repayments.
/// </summary>
/// <remarks>
/// <para><b>What stays here:</b> WHEN and WHETHER things may happen: the state transitions and their
/// guards, ownership of the installments, and coordination.</para>
/// <para><b>What was split out:</b> HOW things are calculated or validated:</para>
/// <list type="bullet">
/// <item>value objects validate themselves: <see cref="Money"/>, <see cref="InterestRate"/>, <see cref="LoanTerm"/>, <see cref="LoanPurpose"/>;</item>
/// <item>product limits live in <see cref="LoanProduct"/>;</item>
/// <item>schedule maths is a strategy: <see cref="IRepaymentScheduleCalculator"/>.</item>
/// </list>
/// <para>Clean Architecture: Domain layer only. No EF Core, ASP.NET or JSON; dates are passed in.</para>
/// </remarks>
public sealed class Loan
{
    private readonly List<Installment> _installments = [];

    private Loan(LoanProductId productId, InterestRate rate, InterestMethod interestMethod, BorrowerId borrowerId,
                 BranchId branchId, StaffId loanOfficerId, Money principal, LoanTerm term, LoanPurpose purpose,
                 DateOnly appliedOn)
    {
        ProductId = productId;
        Rate = rate;
        InterestMethod = interestMethod;
        BorrowerId = borrowerId;
        BranchId = branchId;
        LoanOfficerId = loanOfficerId;
        Principal = principal;
        Term = term;
        Purpose = purpose;
        AppliedOn = appliedOn;
        Status = LoanStatus.Applied;
    }

    // ---------------------------------------------------------------------------------------------
    // Data
    // ---------------------------------------------------------------------------------------------

    /// <summary>Database identity; 0 until the loan is saved.</summary>
    public LoanId Id { get; private set; }

    public LoanProductId ProductId { get; private set; }

    public BorrowerId BorrowerId { get; private set; }

    /// <summary>The branch that owns the loan (staff normally see only their branch's loans).</summary>
    public BranchId BranchId { get; private set; }

    /// <summary>The field officer who submitted the application (the "maker").</summary>
    public StaffId LoanOfficerId { get; private set; }

    public Money Principal { get; private set; }

    public InterestRate Rate { get; private set; }

    public InterestMethod InterestMethod { get; private set; }

    public LoanTerm Term { get; private set; }

    public LoanPurpose Purpose { get; private set; }

    public LoanStatus Status { get; private set; }

    public DateOnly AppliedOn { get; private set; }

    public DateOnly? ApprovedOn { get; private set; }

    /// <summary>The staff member who approved the loan (the "checker").</summary>
    public StaffId? ApprovedBy { get; private set; }

    public DateOnly? RejectedOn { get; private set; }

    public string? RejectionReason { get; private set; }

    public DateOnly? DisbursedOn { get; private set; }

    public DateOnly? ClosedOn { get; private set; }

    /// <summary>The repayment schedule (read-only). Empty until the loan is disbursed.</summary>
    public IReadOnlyList<Installment> Installments => _installments.AsReadOnly();

    /// <summary>Principal + interest. Zero before disbursement.</summary>
    public Money TotalRepayable => Sum(i => i.AmountDue);

    public Money TotalPaid => Sum(i => i.AmountPaid);

    public Money OutstandingBalance => TotalRepayable - TotalPaid;

    // ---------------------------------------------------------------------------------------------
    // Factory
    // ---------------------------------------------------------------------------------------------

    /// <summary>A field officer submits a loan application for a borrower under a loan product.</summary>
    /// <exception cref="DomainException">A required ID is missing, or the product doesn't allow these terms.</exception>
    public static Loan Apply(LoanProduct product, BorrowerId borrowerId, BranchId branchId, StaffId loanOfficerId,
                             Money principal, LoanTerm term, LoanPurpose purpose, DateOnly appliedOn)
    {
        ArgumentNullException.ThrowIfNull(product);
        ArgumentNullException.ThrowIfNull(principal);
        ArgumentNullException.ThrowIfNull(term);
        ArgumentNullException.ThrowIfNull(purpose);

        if (!borrowerId.IsValid) throw new DomainException("A loan must belong to a borrower.");
        if (!branchId.IsValid) throw new DomainException("A loan must belong to a branch.");
        if (!loanOfficerId.IsValid) throw new DomainException("A loan must have a loan officer.");
        product.EnsureAllows(principal, term);

        // Rate and interest method are COPIED from the product: they are the contract terms agreed today,
        // so later changes to the product never change this loan.
        return new Loan(product.Id, product.Rate, product.InterestMethod, borrowerId, branchId, loanOfficerId,
                        principal, term, purpose, appliedOn);
    }

    // ---------------------------------------------------------------------------------------------
    // Persistence support (used by the Infrastructure layer only)
    // ---------------------------------------------------------------------------------------------

    /// <summary>
    /// PERSISTENCE ONLY: rebuilds a loan from stored data. It does NOT re-run the application rules:
    /// the loan was validated when it was created, and the product's rules may have changed since.
    /// </summary>
    /// <remarks>
    /// The domain stays free of database code; it only offers a way to be reconstructed.
    /// (EF Core does this through private constructors and backing fields instead.)
    /// </remarks>
    public static Loan Rehydrate(LoanId id, LoanProductId productId, BorrowerId borrowerId, BranchId branchId,
                                 StaffId loanOfficerId, Money principal, InterestRate rate, InterestMethod interestMethod,
                                 LoanTerm term, LoanPurpose purpose, LoanStatus status, DateOnly appliedOn,
                                 DateOnly? approvedOn, StaffId? approvedBy, DateOnly? rejectedOn, string? rejectionReason)
    {
        return new Loan(productId, rate, interestMethod, borrowerId, branchId, loanOfficerId, principal, term,
                        purpose, appliedOn)
        {
            Id = id,
            Status = status,
            ApprovedOn = approvedOn,
            ApprovedBy = approvedBy,
            RejectedOn = rejectedOn,
            RejectionReason = rejectionReason,
        };
    }

    /// <summary>
    /// Gives a NEW loan the identity the database generated when it was first saved. Allowed only once.
    /// </summary>
    /// <remarks>
    /// Needed because the ID is an auto-increment database column. Designs that generate IDs in the
    /// application (e.g. GUID v7, as in MicrofinanceLab) don't need this method at all.
    /// </remarks>
    public void AssignId(LoanId id)
    {
        if (Id.Value != 0) throw new InvalidOperationException($"Loan already has ID {Id}.");
        if (id.Value <= 0) throw new ArgumentOutOfRangeException(nameof(id), "A database ID must be positive.");
        Id = id;
    }

    // ---------------------------------------------------------------------------------------------
    // Behaviour
    // ---------------------------------------------------------------------------------------------

    /// <summary>A manager approves the application. Maker-checker: the submitting officer cannot approve it.</summary>
    public void Approve(StaffId approvedBy, DateOnly approvedOn)
    {
        EnsureStatus(LoanStatus.Applied, "approve");
        if (!approvedBy.IsValid) throw new DomainException("The approver is required.");
        if (approvedBy == LoanOfficerId)
            throw new DomainException("The loan officer who submitted the application cannot approve it.");
        if (approvedOn < AppliedOn) throw new DomainException("A loan cannot be approved before it was applied for.");

        ApprovedBy = approvedBy;
        ApprovedOn = approvedOn;
        Status = LoanStatus.Approved;
    }

    /// <summary>The application is rejected, with a reason that can be explained to the borrower.</summary>
    public void Reject(string reason, DateOnly rejectedOn)
    {
        EnsureStatus(LoanStatus.Applied, "reject");
        if (string.IsNullOrWhiteSpace(reason)) throw new DomainException("A rejection needs a reason.");
        if (rejectedOn < AppliedOn) throw new DomainException("A loan cannot be rejected before it was applied for.");

        RejectionReason = reason.Trim();
        RejectedOn = rejectedOn;
        Status = LoanStatus.Rejected;
    }

    /// <summary>
    /// The money is paid out to the borrower. The schedule is calculated by the strategy for this loan's
    /// own interest method; the loan then creates and owns the installments.
    /// </summary>
    public void Disburse(DateOnly disbursedOn)
    {
        EnsureStatus(LoanStatus.Approved, "disburse");
        if (disbursedOn < ApprovedOn) throw new DomainException("A loan cannot be disbursed before it was approved.");

        var lines = ScheduleCalculators.For(InterestMethod).Calculate(Principal, Rate, Term, disbursedOn);

        // Trust, but verify: a buggy calculator must never create a schedule that doesn't repay the principal.
        var principalScheduled = lines.Aggregate(Money.Zero(Principal.Currency), (sum, l) => sum + l.Principal);
        if (lines.Count != Term.NumberOfInstallments || principalScheduled != Principal)
            throw new InvalidOperationException($"The {InterestMethod} schedule does not repay the principal exactly.");

        foreach (var line in lines)
            _installments.Add(new Installment(line.Number, line.DueDate, line.Principal, line.Interest));

        DisbursedOn = disbursedOn;
        Status = LoanStatus.Disbursed;
    }

    /// <summary>
    /// Records money received from the borrower. It pays the oldest installments first, can be partial
    /// or cover several installments, and closes the loan when everything is paid.
    /// </summary>
    public void RecordRepayment(Money amount, DateOnly paidOn)
    {
        ArgumentNullException.ThrowIfNull(amount);
        EnsureStatus(LoanStatus.Disbursed, "record a repayment for");
        if (amount.IsZero) throw new DomainException("A repayment must be greater than zero.");
        if (amount.Currency != Principal.Currency) throw new DomainException($"Repayments must be in {Principal.Currency}.");
        if (amount > OutstandingBalance)
            throw new DomainException($"The repayment ({amount}) is more than the outstanding balance ({OutstandingBalance}).");
        if (paidOn < DisbursedOn) throw new DomainException("A repayment cannot be dated before the disbursement.");

        var remaining = amount;
        foreach (var installment in _installments.Where(i => !i.IsPaid))
        {
            if (remaining.IsZero) break;
            remaining = installment.ApplyPayment(remaining, paidOn);
        }

        if (OutstandingBalance.IsZero)
        {
            Status = LoanStatus.Closed;
            ClosedOn = paidOn;
        }
    }

    /// <summary>Installments that were due before <paramref name="asOf"/> and are not fully paid.</summary>
    public IReadOnlyList<Installment> OverdueInstallments(DateOnly asOf) =>
        [.. _installments.Where(i => i.IsOverdueOn(asOf))];

    /// <summary>Days since the oldest unpaid installment fell due (0 if none). Basis for PAR30/PAR90.</summary>
    public int DaysPastDue(DateOnly asOf)
    {
        var oldest = _installments.FirstOrDefault(i => i.IsOverdueOn(asOf));
        return oldest is null ? 0 : asOf.DayNumber - oldest.DueDate.DayNumber;
    }

    // ---------------------------------------------------------------------------------------------
    // Private helpers
    // ---------------------------------------------------------------------------------------------

    private void EnsureStatus(LoanStatus required, string action)
    {
        if (Status != required)
            throw new DomainException($"Cannot {action} a loan that is {Status}; it must be {required}.");
    }

    private Money Sum(Func<Installment, Money> selector) =>
        _installments.Aggregate(Money.Zero(Principal.Currency), (total, i) => total + selector(i));
}
