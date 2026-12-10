namespace MyProject.Domain.Loans;

/// <summary>How often the borrower repays. Microfinance loans are often weekly, collected at center meetings.</summary>
public enum RepaymentFrequency
{
    Weekly = 1,
    Fortnightly = 2,
    Monthly = 3,
}
