using MyProject.Domain.Common;
using MyProject.Domain.Products;

namespace MyProject.Domain.Loans.Scheduling;

/// <summary>
/// Declining balance with equal installments (like an EMI): each period's interest is charged on the
/// balance still owed, so early installments are mostly interest and later ones mostly principal.
/// </summary>
/// <remarks>
/// Installment = P × r × (1 + r)^n / ((1 + r)^n − 1), where r is the per-period rate.
/// Interest is rounded to paise each period; the LAST installment repays whatever principal is left,
/// so the principal parts always add up exactly to the loan amount.
/// </remarks>
public sealed class DecliningBalanceScheduleCalculator : IRepaymentScheduleCalculator
{
    public InterestMethod Method => InterestMethod.DecliningBalance;

    public IReadOnlyList<ScheduleLine> Calculate(Money principal, InterestRate rate, LoanTerm term, DateOnly disbursedOn)
    {
        int n = term.NumberOfInstallments;
        string currency = principal.Currency;
        decimal r = rate.PerPeriod(term.PeriodsPerYear);

        decimal installment = r == 0m
            ? principal.Amount / n
            : principal.Amount * r * Power(1 + r, n) / (Power(1 + r, n) - 1);
        installment = Math.Round(installment, 2, MidpointRounding.AwayFromZero);

        var lines = new List<ScheduleLine>(n);
        var balance = principal;
        for (int i = 1; i <= n; i++)
        {
            var interest = Money.Of(balance.Amount * r, currency);
            var principalPart = i == n
                ? balance                                                   // last: clear the balance exactly
                : Money.Min(Money.Of(installment - interest.Amount, currency), balance);

            lines.Add(new ScheduleLine(i, term.DueDate(disbursedOn, i), principalPart, interest));
            balance -= principalPart;
        }
        return lines;
    }

    /// <summary>Integer power for decimal (Math.Pow only works with double, which would lose precision).</summary>
    private static decimal Power(decimal value, int exponent)
    {
        decimal result = 1m;
        for (int i = 0; i < exponent; i++) result *= value;
        return result;
    }
}
