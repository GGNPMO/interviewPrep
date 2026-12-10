namespace MyProject.Domain.Branches;

/// <summary>Strongly typed ID of a branch office (database identity).</summary>
public readonly record struct BranchId(int Value)
{
    public bool IsValid => Value > 0;

    public override string ToString() => Value.ToString();
}
