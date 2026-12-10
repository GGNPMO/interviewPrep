namespace MyProject.Domain.Staff;

/// <summary>Strongly typed ID of a staff member (loan officer, branch manager, …).</summary>
public readonly record struct StaffId(int Value)
{
    public bool IsValid => Value > 0;

    public override string ToString() => Value.ToString();
}
