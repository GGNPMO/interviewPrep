namespace MyProject.Domain.Products;

/// <summary>How interest is calculated. Defined by the loan product and copied onto each loan.</summary>
public enum InterestMethod
{
    /// <summary>Interest on the ORIGINAL principal for the whole term. Simple to explain; costs the borrower more.</summary>
    Flat = 1,

    /// <summary>Interest on the balance STILL OWED each period (equal installments). Fairer; required by many regulators.</summary>
    DecliningBalance = 2,
}
