namespace MyProject.Domain.Products;

/// <summary>Strongly typed ID of a loan product (database identity).</summary>
public readonly record struct LoanProductId(int Value)
{
    public override string ToString() => Value.ToString();
}
