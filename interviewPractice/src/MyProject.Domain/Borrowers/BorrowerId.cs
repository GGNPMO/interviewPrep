namespace MyProject.Domain.Borrowers;

/// <summary>
/// Strongly typed ID of a borrower (database identity). Wrapping the int lets the compiler catch
/// a branch ID or staff ID passed where a borrower ID is expected.
/// </summary>
public readonly record struct BorrowerId(int Value)
{
    public bool IsValid => Value > 0;

    public override string ToString() => Value.ToString();
}
