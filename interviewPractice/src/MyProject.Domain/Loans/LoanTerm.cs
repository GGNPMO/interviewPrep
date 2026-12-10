using MyProject.Domain.Common;

namespace MyProject.Domain.Loans;

/// <summary>
/// VALUE OBJECT: how long the loan runs: a number of installments at a frequency, e.g. "52 weekly".
/// </summary>
/// <remarks>
/// Before the split, <c>Loan</c> had two loose fields and two <c>switch</c> statements on the frequency.
/// Now the term validates itself and answers its own questions (periods per year, due dates),
/// so no other class needs to switch on <see cref="RepaymentFrequency"/>.
/// The limits here are only sanity limits; the real limits come from the <c>LoanProduct</c>.
/// </remarks>
public sealed record LoanTerm
{
    public const int MaxInstallmentsAllowed = 260; // 5 years of weekly installments

    public LoanTerm(int numberOfInstallments, RepaymentFrequency frequency)
    {
        if (numberOfInstallments is < 1 or > MaxInstallmentsAllowed)
            throw new DomainException($"The number of installments must be between 1 and {MaxInstallmentsAllowed}.");
        if (!Enum.IsDefined(frequency))
            throw new DomainException("Unknown repayment frequency.");

        NumberOfInstallments = numberOfInstallments;
        Frequency = frequency;
    }

    public int NumberOfInstallments { get; }

    public RepaymentFrequency Frequency { get; }

    public int PeriodsPerYear => Frequency switch
    {
        RepaymentFrequency.Weekly => 52,
        RepaymentFrequency.Fortnightly => 26,
        _ => 12,
    };

    /// <summary>Length of the loan in years, e.g. 52 weekly installments = 1 year.</summary>
    public decimal Years => NumberOfInstallments / (decimal)PeriodsPerYear;

    /// <summary>Due date of installment <paramref name="number"/> (1-based) for a loan disbursed on <paramref name="start"/>.</summary>
    public DateOnly DueDate(DateOnly start, int number) => Frequency switch
    {
        RepaymentFrequency.Weekly => start.AddDays(7 * number),
        RepaymentFrequency.Fortnightly => start.AddDays(14 * number),
        _ => start.AddMonths(number),
    };

    public override string ToString() => $"{NumberOfInstallments} {Frequency.ToString().ToLowerInvariant()}";
}
