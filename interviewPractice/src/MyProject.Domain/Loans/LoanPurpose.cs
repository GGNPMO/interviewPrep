using MyProject.Domain.Common;

namespace MyProject.Domain.Loans;

/// <summary>
/// VALUE OBJECT: what the loan is for, e.g. "Buy a dairy cow". Microfinance loans are usually for
/// income generation, and lenders report on loan purposes.
/// </summary>
public sealed record LoanPurpose
{
    public const int MaxLength = 200;

    public LoanPurpose(string description)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new DomainException("The loan purpose is required.");
        var trimmed = description.Trim();
        if (trimmed.Length > MaxLength)
            throw new DomainException($"The loan purpose cannot be longer than {MaxLength} characters.");
        Description = trimmed;
    }

    public string Description { get; }

    public override string ToString() => Description;
}
