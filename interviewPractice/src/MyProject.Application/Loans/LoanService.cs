using MyProject.Domain.Borrowers;
using MyProject.Domain.Branches;
using MyProject.Domain.Common;
using MyProject.Domain.Loans;
using MyProject.Domain.Products;
using MyProject.Domain.Staff;

namespace MyProject.Application.Loans;

/// <summary>The input for applying for a loan: plain values, as they arrive from the API.</summary>
public sealed record ApplyForLoan(int BorrowerId, int BranchId, int LoanOfficerId, decimal Amount,
                                  int NumberOfInstallments, RepaymentFrequency Frequency, string Purpose);

/// <summary>
/// USE CASES. Each method follows the same shape: get or create the aggregate, call ONE domain method, save.
/// </summary>
/// <remarks>
/// The service holds no business rules (those are in <see cref="Loan"/>) and no SQL (that is in
/// Infrastructure). It only coordinates. It depends on the <see cref="ILoanRepository"/> interface,
/// so it can be tested with a fake repository and no database.
/// </remarks>
public sealed class LoanService(ILoanRepository loans, TimeProvider clock)
{
    // Products are not stored in this example, so one fixed product stands in for a product table.
    private static readonly LoanProduct StandardProduct = LoanProduct.Create(
        name: "Standard group loan",
        minPrincipal: Money.Inr(5_000m), maxPrincipal: Money.Inr(100_000m),
        minInstallments: 4, maxInstallments: 104,
        allowedFrequencies: [RepaymentFrequency.Weekly, RepaymentFrequency.Fortnightly, RepaymentFrequency.Monthly],
        rate: new InterestRate(24m), interestMethod: InterestMethod.DecliningBalance);

    /// <summary>SAVE example: a new loan is created by the domain, then inserted.</summary>
    public async Task<LoanId> ApplyAsync(ApplyForLoan command, CancellationToken ct)
    {
        var loan = Loan.Apply(
            StandardProduct,
            new BorrowerId(command.BorrowerId),
            new BranchId(command.BranchId),
            new StaffId(command.LoanOfficerId),
            Money.Inr(command.Amount),
            new LoanTerm(command.NumberOfInstallments, command.Frequency),
            new LoanPurpose(command.Purpose),
            Today());

        await loans.SaveAsync(loan, ct);   // Id == 0, so the repository INSERTs and assigns the new ID
        return loan.Id;
    }

    /// <summary>UPDATE example: load, let the domain change the state, then save.</summary>
    /// <returns>false when no loan has that ID.</returns>
    public async Task<bool> ApproveAsync(int loanId, int approvedBy, CancellationToken ct)
    {
        var loan = await loans.GetByIdAsync(new LoanId(loanId), ct);
        if (loan is null) return false;

        loan.Approve(new StaffId(approvedBy), Today());   // rules (maker-checker, status) run here

        await loans.SaveAsync(loan, ct);   // Id != 0, so the repository UPDATEs
        return true;
    }

    public Task<Loan?> GetAsync(int loanId, CancellationToken ct) => loans.GetByIdAsync(new LoanId(loanId), ct);

    private DateOnly Today() => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
}
