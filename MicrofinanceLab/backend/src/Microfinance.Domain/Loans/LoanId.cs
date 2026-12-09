namespace Microfinance.Domain.Loans;

/// <summary>Strongly typed ID for a loan (see <see cref="Borrowers.BorrowerId"/> for why).</summary>
public readonly record struct LoanId(Guid Value)
{
    public static LoanId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
