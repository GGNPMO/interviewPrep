using MyProject.Domain.Common;

namespace MyProject.Domain.Loans.Scheduling;

/// <summary>
/// One calculated line of a repayment schedule. Plain data: a calculator returns these, and the
/// <see cref="Loan"/> turns them into its own <see cref="Installment"/>s, so the loan stays in control of its state.
/// </summary>
public sealed record ScheduleLine(int Number, DateOnly DueDate, Money Principal, Money Interest)
{
    public Money Total => Principal + Interest;
}
