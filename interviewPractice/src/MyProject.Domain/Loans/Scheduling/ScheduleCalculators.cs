using MyProject.Domain.Products;

namespace MyProject.Domain.Loans.Scheduling;

/// <summary>
/// Picks the calculator for an interest method. The <see cref="Loan"/> uses this with its OWN
/// <see cref="Loan.InterestMethod"/>, so a caller can't accidentally apply the wrong calculation.
/// </summary>
/// <remarks>To add a new method: add the enum value, write a calculator, register it here. <c>Loan</c> doesn't change.</remarks>
public static class ScheduleCalculators
{
    private static readonly Dictionary<InterestMethod, IRepaymentScheduleCalculator> ByMethod =
        new IRepaymentScheduleCalculator[]
        {
            new FlatInterestScheduleCalculator(),
            new DecliningBalanceScheduleCalculator(),
        }.ToDictionary(c => c.Method);

    public static IRepaymentScheduleCalculator For(InterestMethod method) =>
        ByMethod.TryGetValue(method, out var calculator)
            ? calculator
            : throw new NotSupportedException($"No schedule calculator for interest method {method}.");
}
