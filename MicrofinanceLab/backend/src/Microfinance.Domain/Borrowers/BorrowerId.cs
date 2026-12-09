namespace Microfinance.Domain.Borrowers;

/// <summary>
/// STRONGLY TYPED ID for a borrower. Wraps a Guid so the compiler stops us passing a loan ID
/// where a borrower ID is expected (with plain Guids, that bug compiles and runs).
/// </summary>
/// <remarks>The Borrower aggregate itself comes in a later lesson; the Loan only needs its ID.</remarks>
public readonly record struct BorrowerId(Guid Value)
{
    /// <summary>Version 7 GUIDs are time-ordered, which keeps database indexes efficient.</summary>
    public static BorrowerId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
