namespace MyProject.Domain.Loans;

/// <summary>Strongly typed ID of a loan. 0 until the database assigns it when the loan is first saved.</summary>
public readonly record struct LoanId(int Value)
{
    public override string ToString() => Value.ToString();
}
