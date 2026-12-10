using MyProject.Domain.Common;
using MyProject.Domain.Products;

namespace MyProject.Domain.Loans.Scheduling;

/// <summary>
/// Flat interest: total interest = principal × annual rate × years, spread evenly.
/// Example: 10,000 at 26% for 52 weekly installments → interest 2,600 → 52 × (192.31 + 50.00).
/// </summary>
/// <remarks>Each part is rounded to paise; the LAST installment absorbs the rounding difference.</remarks>
public sealed class FlatInterestScheduleCalculator : IRepaymentScheduleCalculator
{
    public InterestMethod Method => InterestMethod.Flat;

    public IReadOnlyList<ScheduleLine> Calculate(Money principal, InterestRate rate, LoanTerm term, DateOnly disbursedOn)
    {
        int n = term.NumberOfInstallments;
        string currency = principal.Currency;

        var totalInterest = Money.Of(principal.Amount * (rate.AnnualPercent / 100m) * term.Years, currency);
        var principalPart = Money.Of(principal.Amount / n, currency);
        var interestPart = Money.Of(totalInterest.Amount / n, currency);

        var lines = new List<ScheduleLine>(n);
        for (int i = 1; i <= n; i++)
        {
            bool last = i == n;
            lines.Add(new ScheduleLine(
                i,
                term.DueDate(disbursedOn, i),
                last ? principal - principalPart * (n - 1) : principalPart,
                last ? totalInterest - interestPart * (n - 1) : interestPart));
        }
        return lines;
    }
}
