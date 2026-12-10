using MyProject.Domain.Common;

namespace MyProject.Domain.Loans;

/// <summary>VALUE OBJECT: an annual interest rate in percent, e.g. 24% per year.</summary>
/// <remarks>
/// A plain <c>decimal</c> is ambiguous: is 24 "24%" or "2400%"? Is 0.24 a rate or a fraction?
/// This type makes it explicit and does the conversion to a per-period rate in one place.
/// </remarks>
public sealed record InterestRate
{
    public InterestRate(decimal annualPercent)
    {
        if (annualPercent is < 0m or > 100m)
            throw new DomainException("An annual interest rate must be between 0% and 100%.");
        AnnualPercent = annualPercent;
    }

    /// <summary>24 means 24% per year.</summary>
    public decimal AnnualPercent { get; }

    /// <summary>The rate for one period as a fraction, e.g. 24% monthly → 0.02.</summary>
    public decimal PerPeriod(int periodsPerYear) => AnnualPercent / 100m / periodsPerYear;

    public override string ToString() => $"{AnnualPercent}% p.a.";
}
