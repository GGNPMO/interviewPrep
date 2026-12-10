using MyProject.Domain.Loans;

namespace MyProject.Application.Loans;

/// <summary>
/// PORT: what the application needs from storage, described in domain terms.
/// </summary>
/// <remarks>
/// It lives in Application (the inner layer), but Infrastructure implements it.
/// So the database depends on the application, not the other way round (Dependency Inversion).
/// No SQL, no connection and no Dapper type appears here.
/// </remarks>
public interface ILoanRepository
{
    Task<Loan?> GetByIdAsync(LoanId id, CancellationToken ct);

    /// <summary>One method for both cases: a new loan (Id 0) is inserted, an existing one is updated.</summary>
    Task SaveAsync(Loan loan, CancellationToken ct);
}
