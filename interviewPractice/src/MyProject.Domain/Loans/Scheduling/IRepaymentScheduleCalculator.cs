using MyProject.Domain.Common;
using MyProject.Domain.Products;

namespace MyProject.Domain.Loans.Scheduling;

/// <summary>
/// STRATEGY: calculates a repayment schedule. One implementation per <see cref="InterestMethod"/>.
/// </summary>
/// <remarks>
/// Rules every implementation must follow (the <see cref="Loan"/> checks the first one):
/// <list type="number">
/// <item>The principal parts add up exactly to the loan principal.</item>
/// <item>Exactly <c>term.NumberOfInstallments</c> lines, numbered 1..n, with due dates from <see cref="LoanTerm.DueDate"/>.</item>
/// <item>Pure calculation: no state, no side effects. Easy to unit test with many numbers.</item>
/// </list>
/// </remarks>
public interface IRepaymentScheduleCalculator
{
    InterestMethod Method { get; }

    IReadOnlyList<ScheduleLine> Calculate(Money principal, InterestRate rate, LoanTerm term, DateOnly disbursedOn);
}
