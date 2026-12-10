using MyProject.Domain.Common;
using MyProject.Domain.Loans;

namespace MyProject.Domain.Products;

/// <summary>
/// AGGREGATE ROOT: a loan product from the catalogue, e.g.
/// "Dairy loan: ₹10,000–₹50,000, 26–52 weekly installments, 24% p.a. declining balance".
/// </summary>
/// <remarks>
/// <para>Before the split, the limits were constants in <c>Loan</c>, so every loan had the same rules.
/// Real microfinance institutions run many products with different limits.</para>
/// <para>A product is a SEPARATE aggregate from Loan: products are managed by head office and change
/// rarely; loans reference the product by ID and COPY the terms they need (rate, interest method) when
/// applying, so changing a product later never changes existing loans.</para>
/// </remarks>
public sealed class LoanProduct
{
    private readonly HashSet<RepaymentFrequency> _allowedFrequencies;

    private LoanProduct(string name, Money minPrincipal, Money maxPrincipal, int minInstallments, int maxInstallments,
                        IEnumerable<RepaymentFrequency> allowedFrequencies, InterestRate rate, InterestMethod interestMethod)
    {
        Name = name;
        MinPrincipal = minPrincipal;
        MaxPrincipal = maxPrincipal;
        MinInstallments = minInstallments;
        MaxInstallments = maxInstallments;
        _allowedFrequencies = [.. allowedFrequencies];
        Rate = rate;
        InterestMethod = interestMethod;
        IsActive = true;
    }

    public LoanProductId Id { get; private set; }

    public string Name { get; private set; }

    public Money MinPrincipal { get; private set; }

    public Money MaxPrincipal { get; private set; }

    public int MinInstallments { get; private set; }

    public int MaxInstallments { get; private set; }

    public IReadOnlySet<RepaymentFrequency> AllowedFrequencies => _allowedFrequencies;

    public InterestRate Rate { get; private set; }

    public InterestMethod InterestMethod { get; private set; }

    /// <summary>Inactive products can't be used for new applications (existing loans are unaffected).</summary>
    public bool IsActive { get; private set; }

    /// <exception cref="DomainException">The product definition is inconsistent.</exception>
    public static LoanProduct Create(string name, Money minPrincipal, Money maxPrincipal, int minInstallments,
                                     int maxInstallments, IEnumerable<RepaymentFrequency> allowedFrequencies,
                                     InterestRate rate, InterestMethod interestMethod)
    {
        ArgumentNullException.ThrowIfNull(minPrincipal);
        ArgumentNullException.ThrowIfNull(maxPrincipal);
        ArgumentNullException.ThrowIfNull(allowedFrequencies);
        ArgumentNullException.ThrowIfNull(rate);

        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("A loan product needs a name.");
        if (minPrincipal.IsZero) throw new DomainException("The minimum loan amount must be greater than zero.");
        if (minPrincipal > maxPrincipal) throw new DomainException("The minimum loan amount cannot be above the maximum.");
        if (minInstallments < 1 || minInstallments > maxInstallments)
            throw new DomainException("The installment range is invalid.");
        if (!Enum.IsDefined(interestMethod)) throw new DomainException("Unknown interest method.");

        var frequencies = allowedFrequencies.ToList();
        if (frequencies.Count == 0) throw new DomainException("A loan product must allow at least one repayment frequency.");

        return new LoanProduct(name.Trim(), minPrincipal, maxPrincipal, minInstallments, maxInstallments,
                               frequencies, rate, interestMethod);
    }

    public void Deactivate() => IsActive = false;

    /// <summary>Checks an application against this product's rules.</summary>
    /// <exception cref="DomainException">The product is inactive or a value is outside its limits.</exception>
    public void EnsureAllows(Money principal, LoanTerm term)
    {
        ArgumentNullException.ThrowIfNull(principal);
        ArgumentNullException.ThrowIfNull(term);

        if (!IsActive)
            throw new DomainException($"The loan product '{Name}' is no longer available.");
        if (principal < MinPrincipal || principal > MaxPrincipal)
            throw new DomainException($"'{Name}' loans must be between {MinPrincipal} and {MaxPrincipal}.");
        if (term.NumberOfInstallments < MinInstallments || term.NumberOfInstallments > MaxInstallments)
            throw new DomainException($"'{Name}' loans must have between {MinInstallments} and {MaxInstallments} installments.");
        if (!_allowedFrequencies.Contains(term.Frequency))
            throw new DomainException($"'{Name}' loans cannot be repaid {term.Frequency.ToString().ToLowerInvariant()}.");
    }
}
